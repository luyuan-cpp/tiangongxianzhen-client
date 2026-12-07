# 天工仙阵 · Unity 全平台跨端客户端 (`tiangongxianzhen-client`)

采用 **3 大运行时底座 + 1 层 `IPlatformService` 平台适配接口 + 主机预留** 解耦架构，覆盖国内外全主流热门平台：

- **PC / 桌面端底座（Windows / macOS）**：Steam（含 Steam Deck）、WeGame、Epic Games Store、TapTap PC、itch.io。
- **原生移动端底座（Android / iOS / 鸿蒙）**：TapTap、好游快爆、B 站游戏中心、4399、App Store、Google Play、华为/小米/OPPO/vivo/应用宝、HarmonyOS NEXT。
- **WebGL / WASM 小游戏与网页底座**：微信(`wx`) / 抖音(`tt`) / 快手(`ks`) / QQ / B 站 / 支付宝 / 厂商快游戏(`qg`) + Discord Activities / YouTube Playables / Poki / CrazyGames / Telegram Mini Apps（统一 WSS/HTTPS，禁止裸 TCP Socket）。
- **主机平台预留**：Switch / Switch 2 / PS5 / Xbox Series X|S（统一手柄输入 + UGUI `EventSystem` + 焦点导航）。

## 本地开发与美术同步（零 LFS 重复）

```powershell
# 在主控仓根目录执行：
python ./tools/sync_art_to_unity.py      # 从 ../art 精选同步 1,046 项正式运行美术（含 19 张本轮修复实战贴图）
python ./tools/build_cdn_bundles.py      # 生成 < 4 MiB 小游戏首包与 StreamingAssets/cdn_manifest.json
```

打开 Unity 后点击顶部菜单 **`天工仙阵 / 1. 扫描 Assets/Art 并生成联机主场景`**，即可自动导入九宫格边距、绑定 `TiangongArtRegistry.asset` 并生成完整挂载 `EventSystem` / `SafeAreaFitter` / `UiFocusNavigator` 的主场景 `Assets/Scenes/TiangongMain.unity`。
