// ============================================================================
// PclFixCore - 核心逻辑（命令行版与 GUI 版共用）
// PCL2 原版游戏下载修复器：反射加载 → IL 解码 → 语义定位 → 等长 7 字节补丁
// 许可：MIT License
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace PclFixCore
{
    // ---------------- IL 解码 ----------------
    public enum OperandKind { None, Byte, Int32, Int64, Float32, Float64, Br8, Br32, Switch, Tok }
    public sealed class OpInfo
    {
        public readonly int Code; public readonly string Name; public readonly OperandKind Kind;
        public OpInfo(int c, string n, OperandKind k) { Code = c; Name = n; Kind = k; }
    }
    public sealed class IlIns
    {
        public int Offset; public OpInfo Op; public int TokOrInt; public long Long;
        public double Dbl; public byte[] SwitchTargets; public int Size;
    }

    public static class IlDecoder
    {
        static readonly Dictionary<int, OpInfo> single = new Dictionary<int, OpInfo>();
        static readonly Dictionary<int, OpInfo> fe = new Dictionary<int, OpInfo>();
        static void S(int c, string n, OperandKind k) { single[c] = new OpInfo(c, n, k); }
        static void F(int c, string n, OperandKind k) { fe[c] = new OpInfo(0xFE00 | c, n, k); }
        static IlDecoder()
        {
            S(0x00, "nop", OperandKind.None); S(0x01, "break", OperandKind.None);
            S(0x02, "ldarg.0", OperandKind.None); S(0x03, "ldarg.1", OperandKind.None);
            S(0x04, "ldarg.2", OperandKind.None); S(0x05, "ldarg.3", OperandKind.None);
            S(0x06, "ldloc.0", OperandKind.None); S(0x07, "ldloc.1", OperandKind.None);
            S(0x08, "ldloc.2", OperandKind.None); S(0x09, "ldloc.3", OperandKind.None);
            S(0x0A, "stloc.0", OperandKind.None); S(0x0B, "stloc.1", OperandKind.None);
            S(0x0C, "stloc.2", OperandKind.None); S(0x0D, "stloc.3", OperandKind.None);
            S(0x0E, "ldarg.s", OperandKind.Byte); S(0x0F, "ldarga.s", OperandKind.Byte);
            S(0x10, "starg.s", OperandKind.Byte); S(0x11, "ldloc.s", OperandKind.Byte);
            S(0x12, "ldloca.s", OperandKind.Byte); S(0x13, "stloc.s", OperandKind.Byte);
            S(0x14, "ldnull", OperandKind.None);
            S(0x15, "ldc.i4.m1", OperandKind.None); S(0x16, "ldc.i4.0", OperandKind.None);
            S(0x17, "ldc.i4.1", OperandKind.None); S(0x18, "ldc.i4.2", OperandKind.None);
            S(0x19, "ldc.i4.3", OperandKind.None); S(0x1A, "ldc.i4.4", OperandKind.None);
            S(0x1B, "ldc.i4.5", OperandKind.None); S(0x1C, "ldc.i4.6", OperandKind.None);
            S(0x1D, "ldc.i4.7", OperandKind.None); S(0x1E, "ldc.i4.8", OperandKind.None);
            S(0x1F, "ldc.i4.s", OperandKind.Byte); S(0x20, "ldc.i4", OperandKind.Int32);
            S(0x21, "ldc.i8", OperandKind.Int64); S(0x22, "ldc.r4", OperandKind.Float32);
            S(0x23, "ldc.r8", OperandKind.Float64);
            S(0x25, "dup", OperandKind.None); S(0x26, "pop", OperandKind.None);
            S(0x27, "jmp", OperandKind.Tok); S(0x28, "call", OperandKind.Tok);
            S(0x29, "calli", OperandKind.Tok); S(0x2A, "ret", OperandKind.None);
            S(0x2B, "br.s", OperandKind.Br8); S(0x2C, "brfalse.s", OperandKind.Br8);
            S(0x2D, "brtrue.s", OperandKind.Br8); S(0x2E, "beq.s", OperandKind.Br8);
            S(0x2F, "bge.s", OperandKind.Br8); S(0x30, "bgt.s", OperandKind.Br8);
            S(0x31, "ble.s", OperandKind.Br8); S(0x32, "blt.s", OperandKind.Br8);
            S(0x33, "bne.un.s", OperandKind.Br8); S(0x34, "bge.un.s", OperandKind.Br8);
            S(0x35, "bgt.un.s", OperandKind.Br8); S(0x36, "ble.un.s", OperandKind.Br8);
            S(0x37, "blt.un.s", OperandKind.Br8);
            S(0x38, "br", OperandKind.Br32); S(0x39, "brfalse", OperandKind.Br32);
            S(0x3A, "brtrue", OperandKind.Br32); S(0x3B, "beq", OperandKind.Br32);
            S(0x3C, "bge", OperandKind.Br32); S(0x3D, "bgt", OperandKind.Br32);
            S(0x3E, "ble", OperandKind.Br32); S(0x3F, "blt", OperandKind.Br32);
            S(0x40, "bne.un", OperandKind.Br32); S(0x41, "bge.un", OperandKind.Br32);
            S(0x42, "bgt.un", OperandKind.Br32); S(0x43, "ble.un", OperandKind.Br32);
            S(0x44, "blt.un", OperandKind.Br32); S(0x45, "switch", OperandKind.Switch);
            S(0x46, "ldind.i1", OperandKind.None); S(0x47, "ldind.u1", OperandKind.None);
            S(0x48, "ldind.i2", OperandKind.None); S(0x49, "ldind.u2", OperandKind.None);
            S(0x4A, "ldind.i4", OperandKind.None); S(0x4B, "ldind.u4", OperandKind.None);
            S(0x4C, "ldind.i8", OperandKind.None); S(0x4D, "ldind.i", OperandKind.None);
            S(0x4E, "ldind.r4", OperandKind.None); S(0x4F, "ldind.r8", OperandKind.None);
            S(0x50, "ldind.ref", OperandKind.None); S(0x51, "stind.ref", OperandKind.None);
            S(0x52, "stind.i1", OperandKind.None); S(0x53, "stind.i2", OperandKind.None);
            S(0x54, "stind.i4", OperandKind.None); S(0x55, "stind.i8", OperandKind.None);
            S(0x56, "stind.r4", OperandKind.None); S(0x57, "stind.r8", OperandKind.None);
            S(0x58, "add", OperandKind.None); S(0x59, "sub", OperandKind.None);
            S(0x5A, "mul", OperandKind.None); S(0x5B, "div", OperandKind.None);
            S(0x5C, "div.un", OperandKind.None); S(0x5D, "rem", OperandKind.None);
            S(0x5E, "rem.un", OperandKind.None); S(0x5F, "and", OperandKind.None);
            S(0x60, "or", OperandKind.None); S(0x61, "xor", OperandKind.None);
            S(0x62, "shl", OperandKind.None); S(0x63, "shr", OperandKind.None);
            S(0x64, "shr.un", OperandKind.None); S(0x65, "neg", OperandKind.None);
            S(0x66, "not", OperandKind.None);
            S(0x67, "conv.i1", OperandKind.None); S(0x68, "conv.i2", OperandKind.None);
            S(0x69, "conv.i4", OperandKind.None); S(0x6A, "conv.i8", OperandKind.None);
            S(0x6B, "conv.r4", OperandKind.None); S(0x6C, "conv.r8", OperandKind.None);
            S(0x6D, "conv.u4", OperandKind.None); S(0x6E, "conv.u8", OperandKind.None);
            S(0x6F, "callvirt", OperandKind.Tok); S(0x70, "cpobj", OperandKind.Tok);
            S(0x71, "ldobj", OperandKind.Tok); S(0x72, "ldstr", OperandKind.Tok);
            S(0x73, "newobj", OperandKind.Tok); S(0x74, "castclass", OperandKind.Tok);
            S(0x75, "isinst", OperandKind.Tok); S(0x76, "conv.r.un", OperandKind.None);
            S(0x79, "unbox", OperandKind.Tok); S(0x7A, "throw", OperandKind.None);
            S(0x7B, "ldfld", OperandKind.Tok); S(0x7C, "ldflda", OperandKind.Tok);
            S(0x7D, "stfld", OperandKind.Tok); S(0x7E, "ldsfld", OperandKind.Tok);
            S(0x7F, "ldsflda", OperandKind.Tok); S(0x80, "stsfld", OperandKind.Tok);
            S(0x81, "stobj", OperandKind.Tok);
            S(0x82, "conv.ovf.i1.un", OperandKind.None); S(0x83, "conv.ovf.i2.un", OperandKind.None);
            S(0x84, "conv.ovf.i4.un", OperandKind.None); S(0x85, "conv.ovf.i8.un", OperandKind.None);
            S(0x86, "conv.ovf.u1.un", OperandKind.None); S(0x87, "conv.ovf.u2.un", OperandKind.None);
            S(0x88, "conv.ovf.u4.un", OperandKind.None); S(0x89, "conv.ovf.u8.un", OperandKind.None);
            S(0x8A, "conv.ovf.i.un", OperandKind.None); S(0x8B, "conv.ovf.u.un", OperandKind.None);
            S(0x8C, "box", OperandKind.Tok); S(0x8D, "newarr", OperandKind.Tok);
            S(0x8E, "ldlen", OperandKind.None); S(0x8F, "ldelema", OperandKind.Tok);
            S(0x90, "ldelem.i1", OperandKind.None); S(0x91, "ldelem.u1", OperandKind.None);
            S(0x92, "ldelem.i2", OperandKind.None); S(0x93, "ldelem.u2", OperandKind.None);
            S(0x94, "ldelem.i4", OperandKind.None); S(0x95, "ldelem.u4", OperandKind.None);
            S(0x96, "ldelem.i8", OperandKind.None); S(0x97, "ldelem.i", OperandKind.None);
            S(0x98, "ldelem.r4", OperandKind.None); S(0x99, "ldelem.r8", OperandKind.None);
            S(0x9A, "ldelem.ref", OperandKind.None); S(0x9B, "stelem.i", OperandKind.None);
            S(0x9C, "stelem.i1", OperandKind.None); S(0x9D, "stelem.i2", OperandKind.None);
            S(0x9E, "stelem.i4", OperandKind.None); S(0x9F, "stelem.r4", OperandKind.None);
            S(0xA0, "stelem.r8", OperandKind.None); S(0xA1, "stelem.ref", OperandKind.None);
            S(0xA2, "ldelem", OperandKind.Tok); S(0xA3, "stelem", OperandKind.Tok);
            S(0xA4, "unbox.any", OperandKind.Tok);
            S(0xB3, "conv.ovf.i1", OperandKind.None); S(0xB4, "conv.ovf.u1", OperandKind.None);
            S(0xB5, "conv.ovf.i2", OperandKind.None); S(0xB6, "conv.ovf.u2", OperandKind.None);
            S(0xB7, "conv.ovf.i4", OperandKind.None); S(0xB8, "conv.ovf.u4", OperandKind.None);
            S(0xB9, "conv.ovf.i8", OperandKind.None); S(0xBA, "conv.ovf.u8", OperandKind.None);
            S(0xC2, "refanyval", OperandKind.Tok); S(0xC3, "ckfinite", OperandKind.None);
            S(0xC6, "mkrefany", OperandKind.Tok);
            S(0xD0, "ldtoken", OperandKind.Tok);
            S(0xD1, "conv.u2", OperandKind.None); S(0xD2, "conv.u1", OperandKind.None);
            S(0xD3, "conv.i", OperandKind.None); S(0xD4, "conv.ovf.i", OperandKind.None);
            S(0xD5, "conv.ovf.u", OperandKind.None); S(0xD6, "add.ovf", OperandKind.None);
            S(0xD7, "add.ovf.un", OperandKind.None); S(0xD8, "mul.ovf", OperandKind.None);
            S(0xD9, "mul.ovf.un", OperandKind.None); S(0xDA, "sub.ovf", OperandKind.None);
            S(0xDB, "sub.ovf.un", OperandKind.None); S(0xDC, "endfinally", OperandKind.None);
            S(0xDD, "leave", OperandKind.Br32); S(0xDE, "leave.s", OperandKind.Br8);
            S(0xDF, "stind.i", OperandKind.None); S(0xE0, "conv.u", OperandKind.None);
            F(0x00, "arglist", OperandKind.None);
            F(0x01, "ceq", OperandKind.None); F(0x02, "cgt", OperandKind.None);
            F(0x03, "cgt.un", OperandKind.None); F(0x04, "clt", OperandKind.None);
            F(0x05, "clt.un", OperandKind.None);
            F(0x06, "ldftn", OperandKind.Tok); F(0x07, "ldvirtftn", OperandKind.Tok);
            F(0x09, "ldarg", OperandKind.Byte); F(0x0A, "ldarga", OperandKind.Byte);
            F(0x0B, "starg", OperandKind.Byte); F(0x0C, "ldloc", OperandKind.Byte);
            F(0x0D, "ldloca", OperandKind.Byte); F(0x0E, "stloc", OperandKind.Byte);
            F(0x0F, "localloc", OperandKind.None);
            F(0x11, "endfilter", OperandKind.None); F(0x12, "unaligned.", OperandKind.Byte);
            F(0x13, "volatile.", OperandKind.None); F(0x14, "tail.", OperandKind.None);
            F(0x15, "initobj", OperandKind.Tok); F(0x16, "constrained.", OperandKind.Tok);
            F(0x17, "cpblk", OperandKind.None); F(0x18, "initblk", OperandKind.None);
            F(0x1A, "rethrow", OperandKind.None);
            F(0x1C, "sizeof", OperandKind.Tok); F(0x1D, "refanytype", OperandKind.None);
            F(0x1E, "readonly.", OperandKind.None);
        }

        public static List<IlIns> Decode(byte[] il)
        {
            var list = new List<IlIns>();
            int i = 0;
            while (i < il.Length)
            {
                var ins = new IlIns { Offset = i };
                int b = il[i];
                OpInfo op = null;
                if (b == 0xFE)
                {
                    if (i + 1 >= il.Length) throw new Exception("FE 前缀越界 @ " + i);
                    int b2 = il[i + 1];
                    fe.TryGetValue(b2, out op);
                    i += 2;
                }
                else
                {
                    single.TryGetValue(b, out op);
                    i += 1;
                }
                if (op == null) throw new Exception(string.Format("未知 opcode 0x{0:X2} @ IL offset {1}", b, ins.Offset));
                ins.Op = op;
                switch (op.Kind)
                {
                    case OperandKind.Byte: ins.TokOrInt = il[i]; i += 1; break;
                    case OperandKind.Int32: case OperandKind.Tok: case OperandKind.Br32:
                        ins.TokOrInt = BitConverter.ToInt32(il, i); i += 4; break;
                    case OperandKind.Int64: ins.Long = BitConverter.ToInt64(il, i); i += 8; break;
                    case OperandKind.Float32: ins.Dbl = BitConverter.ToSingle(il, i); i += 4; break;
                    case OperandKind.Float64: ins.Dbl = BitConverter.ToDouble(il, i); i += 8; break;
                    case OperandKind.Br8: ins.TokOrInt = (sbyte)il[i]; i += 1; break;
                    case OperandKind.Switch:
                        {
                            int n = BitConverter.ToInt32(il, i); i += 4;
                            ins.TokOrInt = n;
                            ins.SwitchTargets = new byte[n * 4];
                            Array.Copy(il, i, ins.SwitchTargets, 0, n * 4); i += n * 4;
                            break;
                        }
                }
                ins.Size = i - ins.Offset;
                list.Add(ins);
            }
            return list;
        }
    }

    // ---------------- 分析结果 ----------------
    public enum PatchState { Patched, NotPatched, NotApplicable, Error }

    public sealed class PclFixResult
    {
        public PatchState State = PatchState.Error;
        public string Message = "";
        public string AssemblyVersion = "";
        public long FileSize = 0;
        public string Sha256 = "";
        public List<string> Details = new List<string>();
        public bool Changed = false;
    }

    // ---------------- 核心引擎 ----------------
    public static class PclFixEngine
    {
        public static PclFixResult Analyze(string path)
        {
            var r = new PclFixResult();
            try
            {
                if (!File.Exists(path)) { r.Message = "文件不存在"; return r; }
                string full = Path.GetFullPath(path);
                byte[] fileBytes = File.ReadAllBytes(full);
                r.FileSize = fileBytes.Length;
                using (var sha = SHA256.Create()) r.Sha256 = BitConverter.ToString(sha.ComputeHash(fileBytes)).Replace("-", "");

                Assembly asm = Assembly.Load(fileBytes);
                r.AssemblyVersion = asm.GetName().Version == null ? "" : asm.GetName().Version.ToString();

                Type[] types = LoadTypes(asm);
                Type pageDownloadInstall = FindType(types, "PCL.PageDownloadInstall");
                Type modDownload = FindType(types, "PCL.ModDownload");
                if (pageDownloadInstall == null || modDownload == null)
                {
                    r.State = PatchState.NotApplicable;
                    r.Message = "不是 PCL 主程序（找不到下载页类型），本工具仅适用于 PCL2 2.99.x";
                    return r;
                }

                FieldInfo dlField = null;
                foreach (var f in modDownload.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
                    if (f.Name == "DlClientListLoader") { dlField = f; break; }
                if (dlField == null)
                {
                    r.State = PatchState.NotApplicable;
                    r.Message = "结构不适用：找不到 ModDownload.DlClientListLoader 字段";
                    return r;
                }

                MethodInfo loaderInit = FindMethod(pageDownloadInstall, "LoaderInit", 0);
                if (loaderInit == null)
                {
                    r.State = PatchState.NotApplicable;
                    r.Message = "结构不适用：找不到 PageDownloadInstall.LoaderInit";
                    return r;
                }
                MethodBody body = loaderInit.GetMethodBody();
                if (body == null) { r.State = PatchState.NotApplicable; r.Message = "LoaderInit 无方法体"; return r; }
                byte[] il = body.GetILAsByteArray();
                var list = IlDecoder.Decode(il);
                Module mod = pageDownloadInstall.Module;

                bool hasFake = false, hasReal = false;
                foreach (var ins in list)
                {
                    if (ins.Op.Name == "ldstr" && ins.Op.Kind == OperandKind.Tok)
                    {
                        string s = "";
                        try { s = mod.ResolveString(ins.TokOrInt); } catch (Exception) { }
                        if (s.Contains("关闭下载")) hasFake = true;
                    }
                    if (ins.Op.Name == "ldsfld" && ins.TokOrInt == dlField.MetadataToken) hasReal = true;
                }

                // 按跳转指令判定实际执行路径（假分支在补丁后仍以不可达代码保留）
                bool hasBrTrueToReal = false, hasBrToReal = false;
                for (int k = 0; k < list.Count; k++)
                {
                    bool isBrTrue = list[k].Op.Name == "brtrue.s";
                    bool isBr = list[k].Op.Name == "br.s";
                    if (!isBrTrue && !isBr) continue;
                    int target = list[k].Offset + list[k].Size + list[k].TokOrInt;
                    bool toReal = false;
                    for (int m = 0; m < list.Count; m++)
                    {
                        if (list[m].Offset < target) continue;
                        if (list[m].Offset > target + 120) break;
                        if (list[m].Op.Name == "ldsfld" && list[m].TokOrInt == dlField.MetadataToken) { toReal = true; break; }
                    }
                    if (toReal)
                    {
                        if (isBrTrue) hasBrTrueToReal = true;
                        else hasBrToReal = true;
                    }
                }

                // 状态判定
                if (hasBrTrueToReal)
                {
                    r.State = PatchState.NotPatched;
                    r.Message = "未打补丁：当前走「关闭下载」占位分支";
                    return r;
                }
                if (hasBrToReal && hasReal)
                {
                    r.State = PatchState.Patched;
                    r.Message = "已打补丁：加载器走真实分支";
                    return r;
                }
                if (!hasFake && hasReal)
                {
                    r.State = PatchState.NotApplicable;
                    r.Message = "该版本未发现下载限制（可能已是正常版本）";
                    return r;
                }
                if (hasFake && !hasReal)
                {
                    r.State = PatchState.NotApplicable;
                    r.Message = "受限结构与预期不同（真实分支缺失），不适用此补丁";
                    return r;
                }
                r.State = PatchState.NotApplicable;
                r.Message = "无法判定的结构";
                return r;
            }
            catch (Exception ex)
            {
                r.State = PatchState.Error;
                r.Message = "分析失败：" + ex.Message;
                return r;
            }
        }

        public static PclFixResult ApplyPatch(string path)
        {
            var r = Analyze(path);
            if (r.State != PatchState.NotPatched)
            {
                r.Changed = false;
                if (r.State == PatchState.Patched) r.Message = "已经打过补丁，无需重复操作";
                else if (r.State != PatchState.Error) r.Message = "此文件不适用补丁：" + r.Message;
                return r;
            }
            try
            {
                string full = Path.GetFullPath(path);
                if (IsFileLocked(full)) { r.State = PatchState.Error; r.Message = "文件正被占用，请先完全退出 PCL"; return r; }

                byte[] fileBytes = File.ReadAllBytes(full);
                Assembly asm = Assembly.Load(fileBytes);
                Type[] types = LoadTypes(asm);
                Type pageDownloadInstall = FindType(types, "PCL.PageDownloadInstall");
                Type modDownload = FindType(types, "PCL.ModDownload");
                FieldInfo dlField = null;
                foreach (var f in modDownload.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
                    if (f.Name == "DlClientListLoader") { dlField = f; break; }

                MethodInfo loaderInit = FindMethod(pageDownloadInstall, "LoaderInit", 0);
                byte[] il = loaderInit.GetMethodBody().GetILAsByteArray();
                var list = IlDecoder.Decode(il);

                // 找 call + brtrue.s，且 brtrue 目标分支内有 ldsfld DlClientListLoader
                int callIdx = -1, brIdx = -1, realBranch = -1;
                for (int k = 0; k + 1 < list.Count; k++)
                {
                    if (list[k].Op.Name == "call" && list[k + 1].Op.Name == "brtrue.s")
                    {
                        int target = list[k + 1].Offset + list[k + 1].Size + list[k + 1].TokOrInt;
                        bool foundReal = false;
                        for (int m = 0; m < list.Count; m++)
                        {
                            if (list[m].Offset < target) continue;
                            if (list[m].Offset > target + 120) break;
                            if (list[m].Op.Name == "ldsfld" && list[m].TokOrInt == dlField.MetadataToken) { foundReal = true; break; }
                        }
                        if (foundReal) { callIdx = k; brIdx = k + 1; realBranch = target; break; }
                    }
                }
                if (callIdx < 0) { r.State = PatchState.NotApplicable; r.Message = "找不到可修补的 call+brtrue.s 序列"; return r; }

                IlIns callIns = list[callIdx], brIns = list[brIdx];
                // 严格校验字节
                if (il[callIns.Offset] != 0x28) { r.State = PatchState.Error; r.Message = "校验失败：位置不是 call"; return r; }
                if (il[brIns.Offset] != 0x2D) { r.State = PatchState.Error; r.Message = "校验失败：位置不是 brtrue.s"; return r; }
                byte disp = il[brIns.Offset + 1];
                if (brIns.Offset + 2 + (sbyte)disp != realBranch) { r.State = PatchState.Error; r.Message = "校验失败：跳转目标不一致"; return r; }

                // 文件字节流中定位：call 起 64 字节模式，唯一命中
                int patLen = Math.Min(64, il.Length - callIns.Offset);
                byte[] pattern = new byte[patLen];
                Array.Copy(il, callIns.Offset, pattern, 0, patLen);
                List<int> hits = FindAll(fileBytes, pattern);
                int pos;
                if (hits.Count == 1) pos = hits[0];
                else
                {
                    hits = FindAll(fileBytes, il);
                    if (hits.Count != 1) { r.State = PatchState.Error; r.Message = "特征定位失败（命中数 " + hits.Count + "），未修改文件"; return r; }
                    pos = hits[0] + callIns.Offset;
                }

                // 替换字节：nop*5 + br.s + disp
                byte[] newSeq = new byte[7];
                for (int i = 0; i < 5; i++) newSeq[i] = 0x00;
                newSeq[5] = 0x2B;
                newSeq[6] = disp;

                string bak = full + ".bak";
                if (!File.Exists(bak)) { File.Copy(full, bak, false); r.Details.Add("已备份：" + bak); }
                else r.Details.Add("备份已存在，保留不覆盖：" + bak);

                using (var fs = new FileStream(full, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    fs.Position = pos;
                    fs.Write(newSeq, 0, 7);
                    fs.Flush(true);
                }
                // 回读校验
                byte[] check = File.ReadAllBytes(full);
                for (int i = 0; i < 7; i++)
                {
                    if (check[pos + i] != newSeq[i])
                    {
                        File.Copy(bak, full, true);
                        r.State = PatchState.Error;
                        r.Message = "回读校验失败，已自动回滚";
                        return r;
                    }
                }
                r.Details.Add(string.Format("补丁写入偏移 0x{0:X}", pos));
                var after = Analyze(path);
                if (after.State != PatchState.Patched)
                {
                    File.Copy(bak, full, true);
                    r.State = PatchState.Error;
                    r.Message = "补丁复核失败，已自动回滚";
                    return r;
                }
                // 刷新补丁后的文件信息
                r.FileSize = after.FileSize;
                r.Sha256 = after.Sha256;
                r.State = PatchState.Patched;
                r.Changed = true;
                r.Message = "补丁完成：原版游戏下载已恢复";
                return r;
            }
            catch (Exception ex)
            {
                r.State = PatchState.Error;
                r.Message = "打补丁失败：" + ex.Message;
                return r;
            }
        }

        public static PclFixResult RestoreBackup(string path)
        {
            var r = new PclFixResult();
            try
            {
                string full = Path.GetFullPath(path);
                string bak = full + ".bak";
                if (!File.Exists(bak)) { r.State = PatchState.Error; r.Message = "没有找到备份文件：" + bak; return r; }
                if (IsFileLocked(full)) { r.State = PatchState.Error; r.Message = "文件正被占用，请先完全退出 PCL"; return r; }
                File.Copy(bak, full, true);
                var after = Analyze(path);
                r.State = after.State;
                r.AssemblyVersion = after.AssemblyVersion;
                r.FileSize = after.FileSize;
                r.Sha256 = after.Sha256;
                r.Changed = true;
                r.Message = "已从备份还原";
                return r;
            }
            catch (Exception ex)
            {
                r.State = PatchState.Error;
                r.Message = "还原失败：" + ex.Message;
                return r;
            }
        }

        public static bool IsFileLocked(string path)
        {
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                return false;
            }
            catch (IOException) { return true; }
            catch (UnauthorizedAccessException) { return true; }
        }

        static Type[] LoadTypes(Assembly asm)
        {
            try { return asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { return ex.Types; }
        }

        static Type FindType(Type[] types, string fullName)
        {
            foreach (var t in types)
                if (t != null && t.FullName == fullName) return t;
            return null;
        }

        static MethodInfo FindMethod(Type t, string name, int paramCount)
        {
            if (t == null) return null;
            foreach (var m in t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
            {
                if (m.Name != name) continue;
                if (paramCount < 0) return m;
                if (m.GetParameters().Length == paramCount) return m;
            }
            return null;
        }

        static List<int> FindAll(byte[] hay, byte[] needle)
        {
            var res = new List<int>();
            if (needle.Length == 0) return res;
            for (int i = 0; i + needle.Length <= hay.Length; i++)
            {
                if (hay[i] != needle[0]) continue;
                bool ok = true;
                for (int j = 1; j < needle.Length; j++)
                    if (hay[i + j] != needle[j]) { ok = false; break; }
                if (ok) res.Add(i);
            }
            return res;
        }
    }
}
