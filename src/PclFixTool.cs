// ============================================================================
// PclFixTool - PCL2 原版游戏下载修复器（PCL2 Vanilla Download Unlock）
// ----------------------------------------------------------------------------
// 针对 Plain Craft Launcher 2 2.99.2.0（官方正式版）恢复「下载 → 原版游戏」：
// 把 PageDownloadInstall.LoaderInit 中 call(get_HasDeveloperKey) + brtrue.s
// 共 7 字节替换为 nop×5 + br.s，无条件跳到真实 DlClientListLoader 分支。
// 等长替换：文件大小 / RVA / 元数据 / 版本号全部不变。
//
// 定位方式（不依赖文件哈希，适配同形态的其他 2.99.x 构建）：
//   1. Assembly.Load(byte[]) 反射加载（不执行代码）
//   2. 自写 IL 解码器反汇编 LoaderInit
//   3. 以 ldstr "关闭下载" 确认受限占位分支存在
//   4. 找 call + brtrue.s 序列，校验跳转目标分支内含 ldsfld DlClientListLoader
//   5. 特征模式在文件字节流中唯一命中后写入，回读校验
//
// 构建：Windows 自带 .NET Framework 4.x csc.exe（C# 5），无第三方依赖
//   build\build.cmd
//
// 用法：
//   PclFixTool.exe patch   "路径\Plain Craft Launcher 2.exe"   （打补丁，自动备份 .bak）
//   PclFixTool.exe analyze "路径\Plain Craft Launcher 2.exe"   （只读分析/查看状态）
//
// 许可：MIT License
// ============================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace PclFixTool
{
    public enum OperandKind { None, Byte, Int32, Int64, Float32, Float64, Br8, Br32, Switch, Tok }
    public sealed class OpInfo
    {
        public readonly int Code; public readonly string Name; public readonly OperandKind Kind;
        public OpInfo(int c, string n, OperandKind k) { Code = c; Name = n; Kind = k; }
    }
    public sealed class IlIns
    {
        public int Offset; public OpInfo Op; public int TokOrInt; public long Long;
        public double Dbl; public byte[] SwitchTargets; public int Size; public string Resolved;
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

    public static class Program
    {
        static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.WriteLine("用法: PclFixTool analyze <exe路径>");
                Console.WriteLine("      PclFixTool patch <exe路径>");
                return 2;
            }
            try
            {
                if (args[0] == "analyze") return Analyze(args[1]);
                if (args[0] == "patch") return Patch(args[1]);
                Console.WriteLine("未知命令: " + args[0]);
                return 2;
            }
            catch (Exception ex)
            {
                Console.WriteLine("出错: " + ex);
                return 1;
            }
        }

        // ---------------- 反射辅助 ----------------
        static Assembly LoadedAsm;
        static Type[] LoadTypes(string path)
        {
            // 用字节加载，避免 LoadFile 对沙箱重映射路径的“网络位置”判定
            Assembly asm = Assembly.Load(File.ReadAllBytes(Path.GetFullPath(path)));
            LoadedAsm = asm;
            Console.WriteLine("[程序集] " + asm.FullName);
            try { return asm.GetTypes(); }
            catch (ReflectionTypeLoadException ex)
            {
                Console.WriteLine("[警告] 部分类型加载失败: " + ex.Message);
                return ex.Types;
            }
        }

        static Type Find(Type[] types, string fullName)
        {
            foreach (var t in types)
                if (t != null && t.FullName == fullName) return t;
            // 兜底：直接按名字拿（GetTypes 失败列表里没有的类型）
            try
            {
                if (LoadedAsm != null)
                {
                    Type t = LoadedAsm.GetType(fullName, false, false);
                    if (t != null) return t;
                }
            }
            catch (Exception) { }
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

        static ConstructorInfo FindCtor(Type t, int paramCount)
        {
            if (t == null) return null;
            foreach (var c in t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                if (c.GetParameters().Length == paramCount) return c;
            return null;
        }

        // ---------------- token 解析 ----------------
        static string ResolveTok(Module mod, int token)
        {
            int kind = token & unchecked((int)0xFF000000);
            try
            {
                switch (kind)
                {
                    case unchecked((int)0x70000000):
                        return "\"" + mod.ResolveString(token) + "\"";
                    case unchecked((int)0x06000000):
                        return MDesc(mod.ResolveMethod(token));
                    case unchecked((int)0x0A000000):
                        {
                            MemberInfo mi = mod.ResolveMember(token);
                            if (mi == null) return "0x" + token.ToString("X8");
                            MethodBase mb = mi as MethodBase;
                            if (mb != null) return MDesc(mb);
                            FieldInfo fi = mi as FieldInfo;
                            if (fi != null) return fi.DeclaringType.FullName + "::" + fi.Name;
                            return mi.ToString();
                        }
                    case unchecked((int)0x04000000):
                        {
                            FieldInfo f = mod.ResolveField(token);
                            if (f == null) return "0x" + token.ToString("X8");
                            return (f.DeclaringType != null ? f.DeclaringType.FullName : "?") + "::" + f.Name;
                        }
                    case unchecked((int)0x02000000):
                        {
                            Type t = mod.ResolveType(token);
                            return t == null ? "0x" + token.ToString("X8") : t.FullName;
                        }
                    default:
                        return "0x" + token.ToString("X8");
                }
            }
            catch (Exception) { return "0x" + token.ToString("X8"); }
        }

        static string MDesc(MethodBase m)
        {
            if (m == null) return "null";
            return (m.DeclaringType != null ? m.DeclaringType.FullName : "?") + "::" + m.Name;
        }

        static string FormatIns(IlIns ins, Module mod)
        {
            string operand = "";
            switch (ins.Op.Kind)
            {
                case OperandKind.Tok: operand = " " + ResolveTok(mod, ins.TokOrInt); break;
                case OperandKind.Byte: operand = " " + ins.TokOrInt.ToString(); break;
                case OperandKind.Int32: operand = " " + ins.TokOrInt.ToString(); break;
                case OperandKind.Int64: operand = " " + ins.Long.ToString(); break;
                case OperandKind.Float32: case OperandKind.Float64: operand = " " + ins.Dbl.ToString("R"); break;
                case OperandKind.Br8: case OperandKind.Br32:
                    operand = " IL_" + (ins.Offset + ins.Size + ins.TokOrInt).ToString("X4"); break;
                case OperandKind.Switch:
                    {
                        var sb = new System.Text.StringBuilder(" (");
                        for (int k = 0; k < ins.TokOrInt; k++)
                        {
                            if (k > 0) sb.Append(", ");
                            int target = BitConverter.ToInt32(ins.SwitchTargets, k * 4);
                            sb.Append("IL_" + (ins.Offset + ins.Size + target).ToString("X4"));
                        }
                        sb.Append(")");
                        operand = sb.ToString();
                        break;
                    }
            }
            return "IL_" + ins.Offset.ToString("X4") + ": " + ins.Op.Name + operand;
        }

        static void DumpMethod(MethodBase m, Module mod)
        {
            if (m == null) { Console.WriteLine("  (方法不存在)"); return; }
            MethodBody body = m.GetMethodBody();
            if (body == null) { Console.WriteLine("  (无方法体)"); return; }
            byte[] il = body.GetILAsByteArray();
            var list = IlDecoder.Decode(il);
            Console.WriteLine("  [方法] " + MDesc(m) + "  IL长度=" + il.Length + " 指令数=" + list.Count);
            foreach (var ins in list) Console.WriteLine("    " + FormatIns(ins, mod));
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

        // ---------------- 分析主流程 ----------------
        static int Analyze(string path)
        {
            if (!File.Exists(path)) { Console.WriteLine("文件不存在: " + path); return 1; }
            byte[] fileBytes = File.ReadAllBytes(path);
            Console.WriteLine("[文件] " + Path.GetFullPath(path) + "  大小=" + fileBytes.Length);

            Type[] types = LoadTypes(path);
            Type modDownload = Find(types, "PCL.ModDownload");
            Type pageDownloadInstall = Find(types, "PCL.PageDownloadInstall");
            Type pageDownloadLeft = Find(types, "PCL.PageDownloadLeft");
            Type pageDownloadModify = Find(types, "PCL.PageDownloadModify");

            Console.WriteLine("ModDownload 类型: " + (modDownload != null ? "存在" : "不存在"));
            Console.WriteLine("PageDownloadInstall 类型: " + (pageDownloadInstall != null ? "存在" : "不存在"));

            if (modDownload != null)
            {
                foreach (var f in modDownload.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
                {
                    if (f.Name == "DlClientListLoader" || f.Name.Contains("DlClient"))
                    {
                        string ftype = "?";
                        try { ftype = f.FieldType.FullName; } catch (Exception) { }
                        Console.WriteLine("[字段] " + modDownload.FullName + "::" + f.Name + "  token=0x" + f.MetadataToken.ToString("X8") + "  类型=" + ftype);
                    }
                }
                // 检查下载实现方法是否被裁剪（RVA=0 即被删）
                Console.WriteLine("=== ModDownload 下载实现方法检查 ===");
                foreach (var m in modDownload.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
                {
                    if (!m.Name.Contains("DlClient") && m.Name != "McInstallStart") continue;
                    MethodBody mb = null;
                    string why = "";
                    try
                    {
                        mb = m.GetMethodBody();
                        if (mb == null) why = "GetMethodBody=null; abstract=" + m.IsAbstract;
                    }
                    catch (Exception ex) { why = "异常: " + ex.GetType().Name + " " + ex.Message; }
                    string sig = "";
                    try
                    {
                        var ps = m.GetParameters();
                        var sb = new System.Text.StringBuilder();
                        foreach (var p in ps) { if (sb.Length > 0) sb.Append(","); sb.Append(p.ParameterType.Name); }
                        sig = "(" + sb.ToString() + ")";
                    }
                    catch (Exception) { }
                    Console.WriteLine("  " + (mb == null ? "[无方法体] " + why + " " : "[有实现 len=" + mb.GetILAsByteArray().Length + "] ") + m.Name + sig);
                }
                Console.WriteLine("=== ModDownload 静态构造函数 .cctor IL ===");
                ConstructorInfo cc = null;
                foreach (var c in modDownload.GetConstructors(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                    if (c.IsStatic) { cc = c; break; }
                DumpMethod(cc, modDownload.Module);
            }

            Console.WriteLine("=== PageDownloadInstall.LoaderInit IL ===");
            Module mod = pageDownloadInstall != null ? pageDownloadInstall.Module : null;
            DumpMethod(FindMethod(pageDownloadInstall, "LoaderInit", 0), mod);

            Console.WriteLine("=== PageDownloadLeft 构造函数 IL ===");
            DumpMethod(FindCtor(pageDownloadLeft, 0), mod);

            Console.WriteLine("=== PageDownloadModify.LoadInstanceFinished 中的 CardMinecraft/Visibility 序列 ===");
            DumpCardSeq(FindMethod(pageDownloadModify, "LoadInstanceFinished", -1), mod);

            Console.WriteLine("=== McInstallStart 开头 12 条指令（检查安装拦截） ===");
            DumpMethodHead(FindMethod(modDownload, "McInstallStart", -1), mod, 12);

            return 0;
        }

        static void DumpMethodHead(MethodBase m, Module mod, int maxIns)
        {
            if (m == null) { Console.WriteLine("  (方法不存在)"); return; }
            MethodBody body = m.GetMethodBody();
            if (body == null) { Console.WriteLine("  (无方法体)"); return; }
            var list = IlDecoder.Decode(body.GetILAsByteArray());
            int n = Math.Min(list.Count, maxIns);
            for (int i = 0; i < n; i++) Console.WriteLine("    " + FormatIns(list[i], mod));
        }

        static void DumpCardSeq(MethodBase m, Module mod)
        {
            if (m == null) { Console.WriteLine("  (方法不存在)"); return; }
            MethodBody body = m.GetMethodBody();
            if (body == null) { Console.WriteLine("  (无方法体)"); return; }
            var list = IlDecoder.Decode(body.GetILAsByteArray());
            for (int i = 0; i + 2 < list.Count; i++)
            {
                string a = list[i].Op.Kind == OperandKind.Tok ? ResolveTok(mod, list[i].TokOrInt) : "";
                string c = list[i + 2].Op.Kind == OperandKind.Tok ? ResolveTok(mod, list[i + 2].TokOrInt) : "";
                if ((a.Contains("get_CardMinecraft") || a.Contains("CardMinecraft")) && c.Contains("set_Visibility"))
                {
                    Console.WriteLine("    序列 @IL_" + list[i].Offset.ToString("X4") + ":");
                    for (int k = i; k <= i + 2; k++) Console.WriteLine("      " + FormatIns(list[k], mod));
                }
            }
        }

        static int Patch(string path)
        {
            if (!File.Exists(path)) { Console.WriteLine("文件不存在: " + path); return 1; }
            string full = Path.GetFullPath(path);
            byte[] fileBytes = File.ReadAllBytes(full);
            Console.WriteLine("[文件] " + full + "  大小=" + fileBytes.Length);

            Type[] types = LoadTypes(path);
            Type pageDownloadInstall = Find(types, "PCL.PageDownloadInstall");
            if (pageDownloadInstall == null) { Console.WriteLine("不是 PCL 主程序：找不到 PCL.PageDownloadInstall"); return 3; }
            Module mod = pageDownloadInstall.Module;
            MethodInfo loaderInit = FindMethod(pageDownloadInstall, "LoaderInit", 0);
            if (loaderInit == null) { Console.WriteLine("找不到 LoaderInit"); return 3; }
            MethodBody body = loaderInit.GetMethodBody();
            if (body == null) { Console.WriteLine("LoaderInit 无方法体"); return 3; }
            byte[] il = body.GetILAsByteArray();
            var list = IlDecoder.Decode(il);

            // 找到 DlClientListLoader 字段 token（用于验证目标分支）
            Type modDownload = Find(types, "PCL.ModDownload");
            FieldInfo dlField = null;
            if (modDownload != null)
            {
                foreach (var f in modDownload.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance))
                    if (f.Name == "DlClientListLoader") { dlField = f; break; }
            }
            if (dlField == null) { Console.WriteLine("找不到 ModDownload.DlClientListLoader 字段，结构不适用"); return 3; }
            Console.WriteLine("[字段] DlClientListLoader token=0x" + dlField.MetadataToken.ToString("X8"));

            // 1. 找假分支特征：ldstr "关闭下载"
            int fakeStart = -1;
            for (int k = 0; k < list.Count; k++)
            {
                if (list[k].Op.Name == "ldstr" && list[k].Op.Kind == OperandKind.Tok)
                {
                    string s = "";
                    try { s = mod.ResolveString(list[k].TokOrInt); } catch (Exception) { }
                    if (s.Contains("关闭下载")) { fakeStart = k; break; }
                }
            }

            // 2. 找 call + brtrue.s 序列，且 brtrue 目标分支里有 ldsfld DlClientListLoader
            int callIdx = -1, brIdx = -1, realBranch = -1;
            for (int k = 0; k + 1 < list.Count; k++)
            {
                if (list[k].Op.Name == "call" && list[k + 1].Op.Name == "brtrue.s")
                {
                    int target = list[k + 1].Offset + list[k + 1].Size + list[k + 1].TokOrInt;
                    // 目标分支后 20 条内找 ldsfld DlClientListLoader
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

            // 3. 已修补判定
            if (callIdx < 0)
            {
                if (fakeStart < 0) { Console.WriteLine("不适用：LoaderInit 中既无「关闭下载」也无可跳转的真实分支（可能已是正常版本）"); return 0; }
                Console.WriteLine("结构异常：找到「关闭下载」但找不到 call+brtrue.s 到 DlClientListLoader 的序列，不适用此补丁"); return 3;
            }
            IlIns callIns = list[callIdx], brIns = list[brIdx];
            Console.WriteLine(string.Format("[定位] call @IL_{0:X4}, brtrue.s @IL_{1:X4} -> IL_{2:X4}", callIns.Offset, brIns.Offset, realBranch));

            // 已修补？
            bool already = true;
            for (int x = 0; x < 5; x++) if (il[callIns.Offset + x] != 0x00) already = false;
            if (il[callIns.Offset + 5] != 0x2B) already = false;
            if (already) { Console.WriteLine("已修补：无需重复操作"); return 0; }

            // 4. 严格校验当前字节确实是 call(5) + brtrue.s(2)
            if (il[callIns.Offset] != 0x28) { Console.WriteLine("校验失败：位置不是 call 指令（0x" + il[callIns.Offset].ToString("X2") + "）"); return 3; }
            if (il[brIns.Offset] != 0x2D) { Console.WriteLine("校验失败：位置不是 brtrue.s 指令（0x" + il[brIns.Offset].ToString("X2") + "）"); return 3; }
            byte disp = il[brIns.Offset + 1];
            if (brIns.Offset + 2 + (sbyte)disp != realBranch) { Console.WriteLine("校验失败：跳转目标计算不一致"); return 3; }

            // 5. 在文件字节流中定位（用 call 起 64 字节作为模式，要求唯一命中）
            int patLen = Math.Min(64, il.Length - callIns.Offset);
            byte[] pattern = new byte[patLen];
            Array.Copy(il, callIns.Offset, pattern, 0, patLen);
            List<int> hits = FindAll(fileBytes, pattern);
            Console.WriteLine("[定位] 模式长度=" + patLen + "  命中数=" + hits.Count);
            if (hits.Count != 1)
            {
                // 用整个方法体再试
                hits = FindAll(fileBytes, il);
                Console.WriteLine("[定位] 改用整个方法体(" + il.Length + "B) 命中数=" + hits.Count);
                if (hits.Count != 1) { Console.WriteLine("错误：模式不唯一或不存在，中止，未修改任何内容"); return 3; }
                // 命中位置 + call 偏移
                int filePos = hits[0] + callIns.Offset;
                WritePatch(full, fileBytes, filePos, disp);
                return VerifyAfter(path);
            }
            int pos = hits[0];
            WritePatch(full, fileBytes, pos, disp);
            return VerifyAfter(path);
        }

        static void WritePatch(string full, byte[] fileBytes, int pos, byte disp)
        {
            // 7 字节: call(5) + brtrue.s(2)  ->  nop*5 + br.s(2)
            byte[] newSeq = new byte[7];
            for (int i = 0; i < 5; i++) newSeq[i] = 0x00;
            newSeq[5] = 0x2B;
            newSeq[6] = disp;
            Console.WriteLine(string.Format("[写入] 文件偏移 0x{0:X}: 原={1} 新={2}",
                pos, BitConverter.ToString(fileBytes, pos, 7), BitConverter.ToString(newSeq)));
            // 备份
            string bak = full + ".bak";
            if (!File.Exists(bak))
            {
                File.Copy(full, bak, false);
                Console.WriteLine("[备份] " + bak);
            }
            else
            {
                Console.WriteLine("[备份] 已存在，不覆盖: " + bak);
            }
            // 写入
            using (var fs = new FileStream(full, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                fs.Position = pos;
                fs.Write(newSeq, 0, 7);
                fs.Flush(true);
            }
            // 回读校验
            byte[] check = File.ReadAllBytes(full);
            for (int i = 0; i < 7; i++)
                if (check[pos + i] != newSeq[i]) { Console.WriteLine("回读校验失败！请从 .bak 还原"); return; }
            Console.WriteLine("[校验] 回读一致，写入成功");
        }

        static int VerifyAfter(string path)
        {
            Console.WriteLine("=== 补丁后重新分析 ===");
            return Analyze(path);
        }
    }
}
