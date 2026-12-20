# Auto Save

Windows 桌面自动保存助手，兼容 32 位与 64 位 Windows（AnyCPU 编译）。

## 功能

- 首次运行自动在exe所在目录创建 `Auto-Save\User-Set\`，用于存放用户配置与缓存文件。
- 主页面左侧列出已添加的保护应用，右侧提供：添加保护应用、删除、刷新、立刻保存、退出。
- 退出时会自动执行一次"立刻保存"。
- 可为每个应用配置主程序路径与多个保护内容路径（文件夹或文件）。
- 每个应用的保护内容备份到 `Auto-Save\<应用名称>\`。

## 目录结构

```
Auto Save.exe             程序主体
Auto-Save/
  User-Set/
    apps.xml              保护应用配置
    backup.log.txt        保存日志
  <应用名称>/             各应用的备份内容
```

## 编译

使用 .NET Framework 自带的 C# 编译器（v4.0.30319）：

```
powershell -ExecutionPolicy Bypass -File build.ps1
```

编译选项：`/target:winexe /platform:anycpu`，单文件、无第三方依赖。
