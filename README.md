# Basler a2A2840-14gcBAS Calibration Toolkit

This repository contains a .NET 8 console application that assists with generating a checkerboard calibration target, collecting calibration images (with Basler Pylon), estimating lens distortion parameters using OpenCVSharp, and applying undistortion to subsequent captures.

## 项目结构

```
CalibrationTool/
  CalibrationTool.csproj
  Program.cs
  ... // 核心逻辑（棋盘生成、Basler 采集、标定、去畸变）
README.md
```

## 运行环境

- Windows 10/11 x64
- .NET 8 SDK
- OpenCVSharp 4.8 及其 Windows 运行时（NuGet 中已引用）
- Basler Pylon SDK 7.x（安装后提供 `Basler.Pylon.dll`）

> **Basler 引用配置**：在构建前设置一个 MSBuild 属性指向 `Basler.Pylon.dll`，例如：
>
> ```powershell
> dotnet build CalibrationTool\CalibrationTool.csproj -p:BaslerPylonPath="C:\\Program Files\\Basler\\pylon 7\\Development\\C#\\Basler.Pylon.dll"
> ```
>
> 如果暂时没有 Basler SDK，也可以通过 `--images` 选项使用已有图像进行标定。

## 使用建议与经验优化

- **标定板**：建议使用 10×7 内角点棋盘（11×8 黑白格），单格边长 20 mm。使用 600 dpi 在 A4 哑光照片纸或铜版纸打印，并贴在平整硬底板上。
- **采集策略**：
  - 预热相机和光源 5–10 分钟，锁定焦距/光圈/曝光。
  - 采集 15–30 张图像，覆盖画面四角、边缘及不同倾角（10°–60°）。
  - 图像略欠曝有利于角点检测，避免反光。
  - 仅保留检测成功的棋盘图像。
- **求参质量**：RMS 重投影误差 ≤ 0.3 px 极佳，≤ 0.5 px 可接受。如超出请补充角度或重拍。
- **上线去畸变**：生产环境推荐使用 `initUndistortRectifyMap + remap` 以提升速度；本工具默认输出 ROI，可选裁剪黑边。

## 编译

```powershell
cd CalibrationTool
# 生成 NuGet 依赖并编译
 dotnet restore
 dotnet build -c Release -p:BaslerPylonPath="C:\\Program Files\\Basler\\pylon 7\\Development\\C#\\Basler.Pylon.dll"
```

生成的可执行文件位于 `CalibrationTool\bin\Release\net8.0`。

## 命令说明

```
CalibrationTool generate-board [options]
CalibrationTool calibrate [options]
CalibrationTool undistort [options]
```

### 1. 生成棋盘格 (`generate-board`)

| 参数 | 说明 | 默认 |
| ---- | ---- | ---- |
| `--cols` | 水平方向内角点个数 | 10 |
| `--rows` | 垂直方向内角点个数 | 7 |
| `--square-mm` | 单格边长（mm） | 20 |
| `--dpi` | 打印分辨率 | 600 |
| `--output` | 输出文件（PNG） | `board.png` |

示例：

```powershell
CalibrationTool.exe generate-board --cols 10 --rows 7 --square-mm 20 --dpi 600 --output board.png
```

### 2. 标定 (`calibrate`)

| 参数 | 说明 | 默认 |
| ---- | ---- | ---- |
| `--cols` / `--rows` | 棋盘内角点数量 | 10 / 7 |
| `--square-mm` | 棋盘单格尺寸 | 20 |
| `--alpha` | `GetOptimalNewCameraMatrix` 的 alpha（0=最大裁剪） | 0 |
| `--target` | 需要的有效图像数量 | 20 |
| `--output` | 标定结果 YAML 文件 | `calibration.yaml` |
| `--save-raw` | 可选，保存采集图像的目录 | 无 |
| `--images` | 使用已有图像目录，跳过 Basler 采集 | 无 |
| `--serial` | （可选）指定 Basler 相机序列号 | 无 |

采集模式下，程序将打开窗口预览：

- 按 **Space** 保存一帧（必须检测到棋盘）。
- 按 **Esc** 中止。

目录模式下，程序会对指定文件夹内的图片逐一检测角点。

输出 YAML 包含：内参、畸变系数、新内参矩阵、有效 ROI、RMS 误差等信息。

### 3. 去畸变 (`undistort`)

| 参数 | 说明 | 默认 |
| ---- | ---- | ---- |
| `--input` | 输入文件或目录 | 必填 |
| `--output` | 输出文件或目录 | 必填 |
| `--params` | 标定参数文件 | `calibration.yaml` |
| `--alpha` | （可选）重新指定 alpha 并重新生成新内参 | 无 |
| `--crop` | 使用有效 ROI 自动裁剪黑边 | 关闭 |

示例：

```powershell
CalibrationTool.exe undistort --input raw --output rectified --params calibration.yaml --crop
```

## 结果文件示例 (`calibration.yaml`)

```yaml
timestamp: "2024-05-01T12:34:56.1234567Z"
image_width: 2840
image_height: 2160
board_cols: 10
board_rows: 7
square_size_mm: 20.0
alpha: 0.0
rms_error: 0.28
camera_matrix: !!opencv-matrix
  rows: 3
  cols: 3
  dt: d
  data: [ ... ]
distortion_coefficients: !!opencv-matrix
  rows: 1
  cols: 8
  dt: d
  data: [k1, k2, p1, p2, k3, k4, k5, k6]
new_camera_matrix: !!opencv-matrix
  rows: 3
  cols: 3
  dt: d
  data: [ ... ]
roi: [x, y, width, height]
images: ["raw/calib_01.png", ...]
```

## 后续拓展

- 可替换为 ChArUco 标定以提升鲁棒性。
- 根据需要引入多线程采集或帧缓存。
- 若对畸变仍不满意，可尝试 OpenCV fisheye 模型或添加更高阶的畸变参数。
