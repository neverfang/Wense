# Wense · 纹色

[简体中文](README.md) · English　 |　 [Download for Windows x64](https://github.com/neverfang/Wense/releases/download/v1.2.0/Wense-Setup-1.2.0.exe) · [Release notes](https://github.com/neverfang/Wense/releases/tag/v1.2.0) · [MIT license](LICENSE)

Wense extracts dominant colors and measures how much of an image each color covers. Select a motif in a textile photograph, compare palettes across a collection, or find colors that often appear together. Images stay on your computer. No account or internet connection is needed to use the app.

![Wense displaying a woven diamond pattern alongside five dominant colors and their shares](docs/screenshots/workspace.png)

## Analyze your first image

Wense requires **64-bit Windows (x64) and .NET Framework 4.8 or later**. The interface is in Simplified Chinese. The installer is unsigned, so Windows may display an unknown publisher warning. It adds desktop and Start menu shortcuts for the current user. You can run Wense without Python, Excel or the .NET SDK.

1. Open the built-in example or press `Ctrl+O` to import one or more images. You can also drag files into the window or paste a screenshot with `Ctrl+V`.
2. Click **框选取色** and drag around the area you want to analyze. This keeps captions, borders and existing color keys out of your sample. Use **重置** to reset the selection.
3. Choose **1–16 colors**. Switch between RGB, HEX, HSV and Lab, then click a row to copy the value. **忽略近白色** excludes near-white pixels throughout the selection, including parts of the motif.
4. Press `Ctrl+S` to [preview the report](docs/screenshots/export.png). Save the source image, swatches, RGB values, percentages and bars as a single PNG or export an Excel workbook. Select **全部** to export all images. Save your results before closing Wense. Image lists and selections only last for the current session.

Supported formats include JPG, PNG, BMP, GIF and TIFF. Wense reads the first frame of animated or multipage files and accepts up to 64 million pixels per file.

## Choose a chart

Open a chart from the top toolbar. Export the full view as a **3120 × 1950 PNG**. For pie charts, bar charts and mosaics, select **仅导出图形** to save just the graphic. Click any preview to enlarge it.

| Color shares · 饼图 | Ranked shares · 柱状图 |
| --- | --- |
| [![Pie chart](docs/screenshots/pie.png)](docs/screenshots/pie.png) | [![Horizontal bar chart](docs/screenshots/bars.png)](docs/screenshots/bars.png) |
| **Mosaic with proportional areas · 主色拼接图** | **One palette per image · 全部** |
| [![Single-image mosaic](docs/screenshots/mosaic.png)](docs/screenshots/mosaic.png) | [![Collection mosaic](docs/screenshots/collection.png)](docs/screenshots/collection.png) |
| **Drag to rotate · HSV 模型** | **Hover to inspect links · 占比网图** |
| [![HSV cylinder](docs/screenshots/hsv.png)](docs/screenshots/hsv.png) | [![Color network](docs/screenshots/network.png)](docs/screenshots/network.png) |

**Comparing images.** Select **全部** to analyze a collection. The mosaic keeps each image’s palette in a separate row, in import order. Other charts cluster the palettes a second time with equal weight per image. For example, a solid blue image and a solid red image each contribute 50% with two clusters, regardless of their resolutions.

**Reading the network.** Node size represents color share. In one image, a link counts horizontal and vertical pixel boundaries between two colors. In a collection, a link counts images containing both colors, once per pair per image. Line widths scale to the largest count in each chart. Use the exported Excel matrix to compare counts across charts.

## Reproducing results

- [Clustering](src/Analysis.cs) uses Euclidean distance in RGB space and K-Means++ initialization. For each image, Wense samples up to 60,000 eligible pixels with a fixed seed of 42 and tries three initializations. It then assigns every eligible pixel to a cluster and computes the mean color and share. Second-stage clustering weights each color by its share within its source image.
- Fully transparent pixels are excluded. Other pixels count equally. The optional near-white filter excludes pixels when all three RGB channels are at least 240. Lab conversion uses sRGB and the D65 white point. The result may contain fewer colors than requested.
- For repeatable comparisons, keep the original files, crop coordinates, cluster counts for both stages and filter settings. Resizing and lossy compression can change the palette. Displayed percentages are rounded.

## Build from source

Install PowerShell 7, the .NET 8 SDK and .NET Framework 4.8 or later on Windows x64. Run this command from the repository root.

```powershell
pwsh -NoProfile -File ./build.ps1 -Test
```

The [build script](build.ps1) generates the app icon and sample pattern, compiles the C# / WPF app, runs the [self-tests](src/Checks.cs) and packages the [NSIS installer](setup.nsi). The first installer build downloads NSIS and checks its SHA-512 digest. Binaries go to `dist/`. Test screenshots and workbooks go to `build/checks-*/`.

To build and test the app without downloading the installer tools, run `pwsh -NoProfile -File ./build.ps1 -AppOnly -Test`. The tests require a Windows desktop session.

## Feedback and license

When [reporting a problem](https://github.com/neverfang/Wense/issues), please include your Windows version, steps to reproduce and analysis settings. Remove sensitive information from any examples you share.

[MIT License](LICENSE) · Copyright © 2026 neverfang
