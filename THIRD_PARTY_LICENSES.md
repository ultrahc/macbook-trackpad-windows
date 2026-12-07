# 第三方组件与授权

本项目**不含**任何第三方驱动二进制文件。安装时由 `fetch-driver.bat` 从官方渠道下载。

---

## mac-precision-touchpad（安装时自动下载，不随本仓库分发）

| 项 | 内容 |
|---|---|
| 上游仓库 | https://github.com/imbushuo/mac-precision-touchpad |
| 使用版本 | Release `2105-3979`（Drivers-amd64-ReleaseMSSigned.zip） |
| 作者 | Bingxing Wang (imbushuo) 及贡献者 |
| 数字签名 | Microsoft Windows Hardware Compatibility Publisher（WHQL） |
| 许可 | SPI 驱动部分：**MIT** ／ USB 驱动部分：**GPL-2.0** |

本项目仅**调用**该驱动，未修改、未再分发其二进制文件。
下载后请遵守上游各自的许可条款；完整许可文本见上游仓库。

---

## 本项目自有代码

`TrackpadGUI/`、`IconGen/`、`probe/`、`*.bat`、`*.ps1` 及文档均为本项目原创，
以 **MIT License** 授权，详见根目录 [`LICENSE`](LICENSE)。
