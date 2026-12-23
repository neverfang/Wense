# 纹色 Wense

简体中文 · [English](README_EN.md)　 |　 [下载 Windows x64 安装包](https://github.com/neverfang/Wense/releases/download/v1.2.0/Wense-Setup-1.2.0.exe) · [版本说明](https://github.com/neverfang/Wense/releases/tag/v1.2.0) · [MIT 许可证](LICENSE)

纹色是一款离线图片取色工具。在一张织物照片上框出纹样，就能看到主色、色值和面积占比。导入一组图片，还可以比较各图的配色，找出经常一起出现的颜色。图片在本机处理，无需账号。

![纹色工作台，左侧为菱花织纹，右侧为五种主色及其占比](docs/screenshots/workspace.png)

## 从第一张图开始

需要 **Windows x64 和 .NET Framework 4.8 或更高版本**。界面为简体中文。安装包未做数字签名，Windows 可能提示发布者未知。运行安装包后，桌面和开始菜单会出现「纹色」。使用时无需 Python、Excel 或 .NET SDK。

1. 打开应用即可查看示例。按 `Ctrl+O` 导入一张或多张图片，也可拖入文件，或按 `Ctrl+V` 粘贴截图。
2. 如果截图中包含文字、边框或已有色卡，点击「框选取色」并拖出目标区域。点「重置」可恢复整图分析。
3. 选择 **1–16** 种主色，切换 RGB、HEX、HSV 或 Lab，点一行复制色值。用「忽略近白色」去掉浅色背景时，图案中的近白色也会被排除。
4. 按 `Ctrl+S` 导出含原图、色块、RGB、占比和条形图的三线表 PNG，或导出带色样的 Excel 工作簿。多图时勾选「全部」即可批量导出。关闭程序前请保存结果，图片列表和选区不会跨会话保留。

支持 JPG、PNG、BMP、GIF、TIFF。每个文件最多 6400 万像素，动图和多页文件只读取第一帧。

## 选择图表

点击顶部图表名称进入预览。完整图表可导出为 **3120 × 1950 PNG**，饼图、柱状图和拼接图还可勾选「仅导出图形」。点击下图可查看大图。

| 查看颜色占比 | 对比相近的比例 |
| --- | --- |
| [![色彩占比饼图](docs/screenshots/pie.png)](docs/screenshots/pie.png) | [![色彩占比柱状图](docs/screenshots/bars.png)](docs/screenshots/bars.png) |
| **单图拼接，面积对应占比** | **图库拼接，每行一张图片** |
| [![单图主色拼接图](docs/screenshots/mosaic.png)](docs/screenshots/mosaic.png) | [![图库主色拼接图](docs/screenshots/collection.png)](docs/screenshots/collection.png) |
| **拖动旋转 HSV 模型** | **悬停查看颜色之间的联系** |
| [![HSV 圆柱模型](docs/screenshots/hsv.png)](docs/screenshots/hsv.png) | [![色彩占比网图](docs/screenshots/network.png)](docs/screenshots/network.png) |

**比较多张图片时**，选「全部」查看图库结果。拼接图按导入顺序逐行保留各图主色。其他图表将各图主色再次聚类，每张图片权重相同。例如一张纯蓝图和一张纯红图，目标色数为 2 时各占 50%，即使两张图的分辨率不同。

**读网图时**，节点大小表示主色占比。单图连线统计不同颜色像素共用的水平或垂直边数。图库连线统计两种颜色共同出现的图片数，每对颜色在同一张图中只计一次。线宽按本图最大值缩放，跨图比较请使用导出的 Excel 关系矩阵。

## 如何复现分析

- [单图与二次聚类](src/Analysis.cs)使用 RGB 欧氏距离和 K-Means++ 初始化。单图以 42 为随机种子，最多抽样 60,000 个有效像素，尝试 3 组初始中心。程序再对所有有效像素归类，计算各类均值和占比。图库二次聚类按各图内部的颜色占比加权。
- 全透明像素不参与统计，其余像素等权。开启近白过滤后，R、G、B 均不低于 240 的像素会被忽略。Lab 按 sRGB 和 D65 白点换算。颜色不足时实际色数会少于设定值。
- 研究中建议保留原始图片、选区坐标、两次聚类色数及过滤设置。缩放和有损压缩都会影响结果，百分比显示也会产生舍入误差。

## 从源码构建

在 Windows x64 上安装 PowerShell 7、.NET 8 SDK 和 .NET Framework 4.8 或更高版本。在项目根目录执行以下命令。

```powershell
pwsh -NoProfile -File ./build.ps1 -Test
```

[构建脚本](build.ps1)会生成图标和示例纹样，编译 C# / WPF 应用，运行[自检](src/Checks.cs)，再用 [NSIS](setup.nsi) 打包。首次打包需要联网下载 NSIS 并校验 SHA-512。生成的应用和安装包位于 `dist/`，测试截图和报表位于 `build/checks-*/`。

只构建应用时可运行 `pwsh -NoProfile -File ./build.ps1 -AppOnly -Test`，跳过安装包工具下载。自检需要 Windows 桌面环境。

## 反馈与许可

欢迎在 [Issues](https://github.com/neverfang/Wense/issues) 中报告问题。请附上系统版本、复现步骤和取色设置。示例图片请先去除敏感内容。

[MIT License](LICENSE) · Copyright © 2026 neverfang
