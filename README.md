# PCL2 原版游戏下载修复器 (PCL2 Vanilla Download Unlock)

> **直接下载**（v1.1.0）：
> - 图形界面版：[`PclFixGui.exe`](https://github.com/tbzuowen-max/PCL2-Download-Fix-2.99.2.0/releases/download/v1.1.0/PclFixGui.exe) —— 免安装，双击即用，支持拖拽
> - 命令行版：[`PclFixTool.exe`](https://github.com/tbzuowen-max/PCL2-Download-Fix-2.99.2.0/releases/download/v1.1.0/PclFixTool.exe)
>
> 仅包含工具，**不包含 PCL 程序本体**。

给 **Plain Craft Launcher 2 2.99.2.0**（Build 421，官方正式版）恢复「下载 → 原版游戏」功能的
最小 IL 补丁工具：**只改 5 个字节**，文件大小、版本号、其余内容完全不变。

> 本仓库**只包含工具源码**，不包含 PCL 程序本体、不包含修改后的 exe，也不分发 PCL 源码。

## 背景：下载功能为什么会坏

PCL2 2.99.2.0 官方构建在 `PageDownloadInstall.LoaderInit` 中把「原版游戏」的真实加载器
放在了 `HasDeveloperKey` 运行时判断的 Else 分支后面，默认执行的是一个必定报错的占位分支
（提示 "PCL 不再提供 MC 下载功能，非常抱歉 qwq……"）。

关键点：真实下载实现（`DlClientListLoader`、`DlClientListMain`、`DlClientListMojangMain` 等）
**仍然完整保留在 exe 里**，只是入口被切走了。因此不需要移植任何代码，只需把分支跳转改回
真实分支即可。

反汇编对照（2.99.2.0, Build 421）：

```
IL_0000: ldarg.0
IL_0001: call    PCL.PageDownloadInstall::ControlInit
IL_0006: call    0x0600041C          ; get_HasDeveloperKey（运行时判断）
IL_000B: brtrue.s IL_0065             ; 有开发者密钥才走真实分支
IL_000D: ...                          ; 默认走这里：假加载器（"关闭下载"）→ 永远报错
IL_0065: ...                          ; 真实分支：ldsfld DlClientListLoader（完好无损）
```

## 补丁做了什么

在 `LoaderInit` 中，把 `call` + `brtrue.s` 这 7 字节整体替换为等长的
`nop × 5` + `br.s`（无条件跳转），执行流变为直接进入真实分支：

```
28 1C 04 00 06 2D 58   →   00 00 00 00 00 2B 58
（call + brtrue.s）        （nop × 5 + br.s，位移不变）
```

- **等长替换**：方法体长度、RVA、元数据、版本号全部不变，PCL 不会触发自我更新
- **栈平衡**：`call` 不再执行，因此不会在栈上残留返回值；跳转目标与原 `brtrue.s` 完全一致
- **不可达代码保留**：原假分支成为不可达代码（JIT 不验证不可达代码），无需删除

## 定位方式（适配其他版本）

工具**不按文件哈希定位**，而是按指令序列语义定位（与
[PCL2Unlock](https://github.com/ailixiyaX/PCL2Unlock) 的思路一致），对同一形态的
其他 2.99.x 构建也适用：

1. 反射加载程序集（`Assembly.Load(byte[])`，不执行任何代码）
2. 自写 IL 解码器反汇编 `PageDownloadInstall.LoaderInit`
3. 找到 `ldstr "关闭下载"`（受限占位分支的特征）
4. 找到 `call` + `brtrue.s`，并校验跳转目标分支内 120 字节范围内存在
   `ldsfld ModDownload::DlClientListLoader`（确认是真实分支才动手）
5. 把 `call` 起 64 字节作为特征模式在文件字节流中搜索，要求**唯一命中**
6. 写入 7 字节替换 → 回读校验 → 不一致立即从备份回滚

## 用法

### 图形界面版（推荐）

双击 `PclFixGui.exe`，工具会自动检测常见位置的 PCL 主程序；也可以把 `Plain Craft Launcher 2.exe`
**直接拖进窗口**或点「浏览」选择。然后：

- 状态显示**橙色「未打补丁」**→ 点「打 补 丁」
- 状态变为**绿色「补丁完成」**即成功；「还原备份」可一键恢复原文件
- 已打补丁 / 版本不适用 / 文件被占用等情况都会明确提示

### 命令行版

```bat
PclFixTool.exe patch   "D:\你的目录\Plain Craft Launcher 2.exe"   rem 打补丁（自动备份 .bak）
PclFixTool.exe analyze "D:\你的目录\Plain Craft Launcher 2.exe"   rem 只读分析/查看状态
PclFixTool.exe restore "D:\你的目录\Plain Craft Launcher 2.exe"   rem 从备份还原
```

### 编译

需要 Windows 自带 .NET Framework 4.x 的 `csc.exe`（C# 5），无任何第三方依赖：

```bat
build\build.cmd
```

同时生成 `PclFixTool.exe`（命令行）与 `PclFixGui.exe`（图形界面）两个版本，共用
`src/PclFixCore.cs` 核心逻辑。

## 验证

启动 PCL → 顶部「下载」→ 左侧「原版游戏」，应出现版本列表
（最新版本 / 正式版 / 预览版 / 远古版 / 愚人节版）。

若仍失败，查看 exe 旁 `PCL\Log1.txt`：

- 补丁生效：出现 `加载器 LoaderTask`2 DlClientList Mojang 状态改变：Loading`
  及 `发起网络请求（GET，https://launchermeta.mojang.com/...）`
- 未生效：出现 `加载线程 关闭下载 出错` / `PCL 不再提供 MC 下载功能`

## 适用范围与局限

| 项 | 说明 |
|---|---|
| 适配版本 | PCL2 **2.99.2.0**（Build 421，官方正式版，SHA-256 见下方）；同一形态的其他 2.99.x 构建可自动识别 |
| 已验证 | 2.99.2.0：补丁后启动正常，`DlClientList Mojang` 加载器真实执行，无任何 "关闭下载" 报错 |
| 不包含 | 整合包安装等其他受限功能；本工具只恢复「原版游戏」下载入口 |
| 失效条件 | PCL 自动更新到新版本后会覆盖主程序，补丁失效，需重新执行工具 |
| 网络 | 补丁不改下载源、不改网络行为；能否访问 Mojang / BMCLAPI 取决于你的网络 |

已验证的 2.99.2.0 官方版：

```
原版    SHA-256 8799C6F7DCFD09F02F3F9C74BCDA03740210248798702094BCA4C08BBFD8F985
        MD5     40abbd16ba4122b528c094faf72dd27c（6,042,624 字节）
补丁后  SHA-256 04EAA326885694EE41F212B49A72FE9B0E6C3F86543AAB6DE7D048FA5780B065
        MD5     2155292b2142b8f7ff883bc27860f50d（大小不变）
```

## 相关项目

- [hanson828/pcl2-download-fixed](https://github.com/hanson828/pcl2-download-fixed) —— 2.99.0.0 (Build 413) 的 48 字节等长 IL 补丁
- [ailixiyaX/PCL2Unlock](https://github.com/ailixiyaX/PCL2Unlock) —— 2.99.x 系列 7 处补丁点的图形化工具（含整合包等）
- [Hungtalk/pcl-download-restore](https://github.com/Hungtalk/pcl-download-restore) —— 2.99.0.0 / 2.99.0.1 的哈希强校验脚本
- 官方源码：[Meloong-Git/PCL](https://github.com/Meloong-Git/PCL)

## 免责声明

- 本项目是**本地二进制研究示例**：演示如何定位一个 WPF/VB.NET 程序里的特定分支并做等长 IL 替换。
- 它不包含、不提供、不分发任何游戏本体或 Mojang 的下载内容；补丁效果只是让 PCL2 自己原有的下载逻辑重新可达。
- 本项目与 PCL 官方（龙腾猫跃 / 成都瓜皮龙科技有限公司 / Meloong-Git）**无任何关系**，不代表官方立场。
- PCL2 的版权归原作者（LTCatt / 龙腾猫跃）所有，本项目遵循其《PCL 存储库使用指南》的轻度使用要求；Minecraft 归 Mojang / Microsoft 所有。
- 本工具只应作用于**你自己持有**的副本；**请勿分发修改后的 PCL 副本**——《PCL 分发有限许可》仅授权分发原样副本。
- 请自行确认你所在地区的法律法规允许这么做。
- 使用本工具的风险（包括主程序损坏、更新失效、账号或合规风险）由使用者自行承担。

## 许可

本项目代码以 [MIT License](LICENSE) 发布。
