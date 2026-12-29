# KivotosMod

《泰拉瑞亚》的《蔚蓝档案》主题 tModLoader 模组。通过什亭之匣管理学员外观、收取邮件、购买物品和升级专属武器。商店订单由无人机配送。

## 开始游戏

- **打开平板**　打开背包，左键点击平板图标。按住右键可以拖动图标或平板窗口。
- **制作什亭之匣**　在工作台用 10 个玻璃和 1 颗坠落之星合成。选中它时打开平板，切换物品时关闭。背包快捷入口无需合成。
- **使用技能**　手持 5 级及以上的学员武器时，默认按鼠标中键开启护盾。使用满级未花专武，在 Boss 战或特殊事件中积满能量后，默认按 `X` 开启 EX 领域。两项按键都可在控制设置中修改。
- **切换语言**　模组设置提供中文、英语、日语、韩语和自动匹配。自动匹配找不到对应语言时使用英语。

## 从源码构建

本版本在 Terraria 1.4.4.9、tModLoader 2026.10.3.1 和 .NET 8 SDK 下验证。

1. 通过 tModLoader 的模组开发菜单打开 `ModSources`，确认其中已有 `tModLoader.targets`。
2. 将仓库放在 `ModSources/KivotosMod`，确认 `build.txt` 位于该目录的第一层。
3. 在 tModLoader 中构建并重新加载，或在仓库根目录执行以下命令。

```sh
dotnet build KivotosMod.csproj -c Release
```

如果仓库放在其他目录，Windows 会尝试从当前用户的文档目录查找默认的 `tModLoader.targets`。自定义存档路径可通过 `-p:TmlTargets="完整路径/tModLoader.targets"` 指定。测试也可通过同名环境变量读取该路径。

## 源码导航

| 目录 | 内容 |
| --- | --- |
| [Content/Tablet](Content/Tablet) | 什亭之匣、商店、邮件、配送、升级和联机消息 |
| [Content/Items](Content/Items) · [Content/Projs](Content/Projs) | 武器、时装、开发道具、持枪动作和弹幕 |
| [Content/Skills](Content/Skills) · [Content/MeteorRain](Content/MeteorRain) | 护盾、未花 EX、领域和流星效果 |
| [Cores](Cores) · [Globals](Globals) | 光环、粒子、分层绘制、全局钩子和模组配置 |
| [Assets](Assets) · [Content/UI](Content/UI) | 贴图、声音、动画、着色器和主菜单 |
| [Localization](Localization) · [Assets/Localization](Assets/Localization) | tModLoader 语言文件、四语文本和字形图集 |

`Assets` 中的 `.bin`、`.frames`、`.mp4`、`.fxc` 和 `.xnb` 由模组直接加载。更新资源时请保留它们及对应的目录结构。根目录的 `Tools/` 用于本地素材处理，游戏道具源码位于 [Content/Items/Tools](Content/Items/Tools)。

## 运行测试

在仓库根目录使用 PowerShell 7 运行 [测试脚本](Tests/Run.ps1)。脚本检查未花 EX 时间线、流星轨迹与碰撞、护盾状态及同步、购物数量、结算和配送。平板与护盾测试模拟游戏接口，画面及真实联机效果仍需进游戏验证。

```powershell
pwsh -NoProfile -File Tests/Run.ps1
```

## 制作与致谢

完整名单可在 Kivotos 主题主菜单的贡献者页面查看，文本见 [Strings.json](Assets/Localization/Strings.json) 的 `Credits.*` 条目。

- Spine Runtimes 3.8 和 4.2 的来源与修改记录分别见 [Spine38](ThirdParty/Spine38/PROVENANCE.txt) 和 [Spine42](ThirdParty/Spine42/PROVENANCE.txt)。对应许可见 [3.8 许可](ThirdParty/Spine38/LICENSE.txt) 和 [4.2 许可](ThirdParty/Spine42/LICENSE.txt)。
- Noto Sans CJK 字体许可见 [SIL Open Font License](Assets/Localization/NotoSansCJK-OFL.txt)。
