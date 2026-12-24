# 第三方声明与许可说明 (Third-Party Notices)

本项目 **桌无界 (Desk without Borders / DWB)** 整体作品及 `imsancn` 的全部新增与修改内容采用 **GNU General Public License v3.0 (GPL-3.0)** 开源协议发布，完整协议正文见仓库根目录 [`LICENSE`](LICENSE) 文件。

本项目基于并使用了以下采用宽松开源协议（MIT）的上游源码与第三方依赖；根据其原许可条款要求，在此完整保留其版权声明与许可文本。

---

## 1. 上游项目：Microsoft PowerToys - Mouse without Borders

- 上游仓库：<https://github.com/microsoft/PowerToys>
- 参考提交：`9c158304dc9e30ab2cc28c7e3c86a089a8db6fd2`（`2026-12-23`）
- 原作者：Truong Do (Đỗ Đức Trường)
- 原许可协议：MIT License

本仓库中源自上游 PowerToys 的源码文件保留了其原始文件头中的微软版权与 MIT 声明。上游项目的原始许可文本如下：

```text
The MIT License

Copyright (c) Microsoft Corporation. All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
```

---

## 2. 直接 NuGet 第三方依赖（MIT License）

以下依赖项配置于 `Directory.Packages.props`，均采用 MIT License：

| 包名 | 版本 | 许可协议 |
| :--- | :--- | :--- |
| `MessagePack` | `3.1.9` | MIT |
| `Microsoft.Bcl.AsyncInterfaces` | `11.0.1` | MIT |
| `Microsoft.Extensions.DependencyInjection` | `11.0.1` | MIT |
| `Microsoft.Extensions.Hosting` | `11.0.1` | MIT |
| `Microsoft.Extensions.Hosting.WindowsServices` | `11.0.1` | MIT |
| `Microsoft.Extensions.Logging` | `11.0.1` | MIT |
| `Microsoft.Extensions.Logging.Abstractions` | `11.0.1` | MIT |
| `Newtonsoft.Json` | `13.0.4` | MIT |
| `StreamJsonRpc` | `2.21.69` | MIT |
| `System.Diagnostics.EventLog` | `11.0.1` | MIT |
| `System.Drawing.Common` | `11.0.1` | MIT |
| `System.IO.Abstractions` | `23.1.1` | MIT |
| `System.ServiceProcess.ServiceController` | `11.0.1` | MIT |
| `System.Text.Json` | `11.0.1` | MIT |
