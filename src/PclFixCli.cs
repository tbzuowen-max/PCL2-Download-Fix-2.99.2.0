// ============================================================================
// PclFixCli - PCL2 原版游戏下载修复器（命令行版）
// 许可：MIT License
// ============================================================================
using System;
using PclFixCore;

static class PclFixCli
{
    static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.WriteLine("PCL2 原版游戏下载修复器（命令行版）");
            Console.WriteLine("用法:");
            Console.WriteLine("  PclFixTool.exe patch   \"路径\\Plain Craft Launcher 2.exe\"   打补丁（自动备份 .bak）");
            Console.WriteLine("  PclFixTool.exe analyze \"路径\\Plain Craft Launcher 2.exe\"   只读分析/查看状态");
            Console.WriteLine("  PclFixTool.exe restore \"路径\\Plain Craft Launcher 2.exe\"   从备份还原");
            return 2;
        }
        try
        {
            PclFixResult r;
            switch (args[0].ToLower())
            {
                case "analyze":
                    r = PclFixEngine.Analyze(args[1]);
                    Print(r);
                    return r.State == PatchState.Error ? 1 : 0;
                case "patch":
                    r = PclFixEngine.ApplyPatch(args[1]);
                    Print(r);
                    return r.State == PatchState.Patched ? 0 : 1;
                case "restore":
                    r = PclFixEngine.RestoreBackup(args[1]);
                    Print(r);
                    return r.Changed ? 0 : 1;
                default:
                    Console.WriteLine("未知命令: " + args[0]);
                    return 2;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine("出错: " + ex.Message);
            return 1;
        }
    }

    static void Print(PclFixResult r)
    {
        Console.WriteLine("[状态] " + StateText(r.State));
        Console.WriteLine("[结果] " + r.Message);
        Console.WriteLine("[文件] 版本=" + (string.IsNullOrEmpty(r.AssemblyVersion) ? "?" : r.AssemblyVersion)
            + " 大小=" + r.FileSize + " SHA-256=" + r.Sha256);
        foreach (var d in r.Details) Console.WriteLine("[细节] " + d);
    }

    static string StateText(PatchState s)
    {
        switch (s)
        {
            case PatchState.Patched: return "已打补丁";
            case PatchState.NotPatched: return "未打补丁";
            case PatchState.NotApplicable: return "不适用";
            default: return "错误";
        }
    }
}
