![三条启动线路汇合后分开](./assets/line.png)

# TrayLark · 云雀启动器

TrayLark 是基于 C#、WPF 和 .NET Framework 4.8 开发的 Windows 托盘启动器。它集中管理 Antigravity、Codex 和 Gemini 的启动入口，支持按应用配置本地代理，无需更改系统代理设置。

**[下载 Windows x64 便携版](https://github.com/PhyJason/TrayLark/releases/tag/v1.4.0)** · v1.4.0 预发行 · [快速开始](#快速开始)

## 实际效果

[![上方查看端口，下方给每个应用单独切换代理，点图查看原尺寸](./assets/traylark-preview.png)](./assets/traylark-preview.png)

应用卡片中的「独立代理」开关在下次启动时生效。上图由程序渲染，端口和进程状态均为示例数据。

## 典型场景

对于已配置启动参数的 Antigravity 快捷方式，可将 `.lnk` 文件拖入设置页。TrayLark 通过 Windows Shell 的 `IShellLinkW` 接口读取目标路径、原始参数和工作目录，在启动时合并追加参数，保留原文件。

## 快速开始

运行环境为 Windows 10 / 11 x64 和 .NET Framework 4.8。首次运行后，主窗口显示各应用的启动卡片。仅需启动应用时可关闭独立代理。

1. 在 [Releases](https://github.com/PhyJason/TrayLark/releases) 选择附件 `TrayLark-1.4.0-windows-x64.zip`。将便携包解压到固定文件夹，退出正在运行的旧版 Trio 或 TrayLark 启动器，双击 `TrayLark.exe`。应用本身不需要管理员权限。可以在设置中点「创建 TrayLark 桌面快捷方式」，它会新建 `TrayLark.lnk`，同名入口指向别处时不会覆盖。
2. 让代理软件在本机监听。点「代理设置」，选混合端口、HTTP 或 SOCKS5，填写相应端口并保存。默认值为 `127.0.0.1:7890`。支持无需认证的本机回环代理，不需要填写代理软件路径。
3. 在应用卡片上单独打开或关闭「独立代理」。首次使用时，检查自动查找出的入口。如果某个应用未安装，可跳过。点击「浏览」手动指定，点「自动」重新查找。
4. 点击要使用的应用的「启动」。已运行时，按钮会切换到现有窗口。保存工作后，通过应用自身的退出菜单完全退出，再启动，才能使用新的参数与代理。右上角 × 将 TrayLark 收到托盘，右键托盘可退出。
5. 「结束进程」会直接终止当前 Windows 会话中匹配的进程，没有二次确认，可能丢失未保存内容。登录自启仅启动 TrayLark，系统中的其他启动任务仍独立生效。

## 状态与限制

[Windows 测试](https://github.com/PhyJason/TrayLark/actions/runs/49981708974)使用临时接收程序检查参数、代理环境和中文路径。未验证 Codex 账户联网。Gemini 原生版可能无法加载或发消息，可试「代理网页版」，需要单独登录。便携包未签名。

[构建记录](https://github.com/PhyJason/TrayLark/actions/workflows/build.yml) · [反馈问题](https://github.com/PhyJason/TrayLark/issues) · [MIT](LICENSE)

## 反重力快捷方式与启动参数

点 Antigravity 卡片下方的「快捷方式与启动参数」。第一行可以粘贴完整的 `.lnk` 路径、拖入一个快捷方式或点「浏览」。只选自己信任、直接指向 `Antigravity.exe` 的本机快捷方式。查看程序目标、起始位置和原有参数，长内容可悬停查看。点「保存设置」生效。

- **自动模式** 会检查个人与公共桌面、开始菜单程序目录及其中的 Antigravity 子目录，寻找 `Antigravity.lnk`，优先选带调试端口参数的有效快捷方式。没有快捷方式时才查找 EXE。旧版已经手动选了 EXE 的用户，可点一次「自动」并保存。
- **手动模式** 保存具体路径。快捷方式失效时要求重新选择，不会悄悄改用另一个 EXE。主动选 EXE 会跳过快捷方式及其参数。
- **追加参数** 可以留空，只写需要补充的启动选项。含空格的参数值用英文双引号包起来。「清空」仅清除追加内容。不要填 EXE 路径、命令脚本、密码或访问令牌。参数可能保存在本地明文配置与进程命令行中。
- **启动方式** 每次启动时重新读取原始快捷方式。主按钮和托盘共用同一路径。TrayLark 在独立子进程内调用 Windows Shell 打开实际的 `.lnk`，保留其参数与起始位置。追加参数和独立代理参数跟在原参数之后。TrayLark 不编辑原始快捷方式，也不会为所有人默认开启远程调试。
- 独立代理打开时，已有的代理选项可能与 TrayLark 冲突。请去掉重复项或关闭反重力卡片的独立代理。关闭后 TrayLark 不追加代理参数，原快捷方式和父进程已有的网络配置仍保留。

### agy-capsule 提示 F1 时

| 现象 | 先做什么 |
| --- | --- |
| 提示快捷方式参数仍在，但本次未加载 | 保存工作，完全退出反重力，等卡片显示未启动，再经 TrayLark 启动。无需先重装插件。 |
| 应用自动更新后重启、旧脚本、固定项或其他入口先打开了应用 | 核对第一次启动的入口。自动重启可能跳过桌面快捷方式。再次点启动可能只复用原进程。 |
| 更新或重装后换了快捷方式 | 查看目标、起始位置和原有参数。确认插件确实需要调试后，才按插件说明补缺失的项。 |
| 已有 `--remote-debugging-port=0` 和 `--remote-debugging-address=127.0.0.1` | 追加栏留空。前者请求动态端口，后者限定本机回环。避免重复添加，也不要向外网开放调试接口。 |
| 已含参数却没有显示监听 | 当前检测只读默认配置目录 `DevToolsActivePort` 的端口号，并核对目标进程的本机 IPv4 监听。自定义配置目录、固定端口、不同权限或应用刚启动时可能无法确认。重新打开设置刷新。 |
| 已监听但仍没有胶囊，或其他插件失败 | 查看插件自身的错误信息、是否启用、当前配置目录、依赖及与应用版本的兼容性。监听只证明端口存在。其他插件未必依赖此参数。 |

## 代理和诊断

| 应用 | 独立代理开启时 |
| --- | --- |
| Antigravity | 通过快捷方式或手动选择的程序传入 Chromium 代理参数、回环绕过列表和进程环境变量。 |
| ChatGPT / Codex | 商店版先尝试执行别名，失败可通过 Windows 应用激活，后一种方式只传启动参数。卡片上的「诊断启动入口」会实际请求启动。 |
| Gemini | 原生客户端只传进程代理环境变量。窗口可打开也可能无法加载或发消息。「代理网页版」使用独立的 Edge 或 Chrome 配置目录，需单独登录。 |

混合端口使用 HTTP 作为 Chromium 和 `HTTP_PROXY`、`HTTPS_PROXY` 的协议，`ALL_PROXY` 使用同端口的 SOCKS5。纯 HTTP 或 SOCKS5 模式统一使用所选协议。应用、扩展和子进程可能采用自己的网络配置。TrayLark 不改系统代理、路由或 TUN，不启动代理客户端，不等待其端口。

卡片显示目标进程当前到所选本机端口的 TCP 连接，短连接可能错过。进程统计和结束操作按当前会话和完整 EXE 路径匹配，包括同路径的多实例、反重力安装目录内的 `language_server.exe`、Gemini 版本目录内的 `GeminiAppLauncher.exe` 和 `GeminiCrashpadHandler.exe`。Codex 卡片不按名称终止独立的 CLI 或终端。

- **落地 IP** 通过所选代理查询 ipwho.is，失败时尝试 Cloudflare trace。地区为估算值，各站点可能按域名分流。
- **测延迟** 并行测量 GitHub、Google、OpenAI、YouTube 的 HTTPS HEAD 首字节耗时，包括连接、TLS 和站点响应。错误响应也可能有耗时，悬停或打开「活动记录」查看状态码。
- 查询与延迟使用系统目录的 `curl.exe`，仅反映 TrayLark 发出的请求。TrayLark 不测下载速度。

## 设置与升级

第一次打开 TrayLark 时，如果还没有新配置，会从 `%LOCALAPPDATA%\TrioLauncher` 读取旧版的端口、代理开关、路径和反重力追加参数。按「保存设置」后，配置写入 `%LOCALAPPDATA%\TrayLark\settings-v3.xml`。旧配置不变。相同协议和端口已有 Gemini 网页配置时会继续使用该目录。

如果之前在 Trio 中开启了登录自启，请先把新程序放到固定位置，再保存一次设置。识别到旧的 Trio 启动项时会更新该入口，避免重复启动。桌面上的旧快捷方式不会自动替换，可点「创建 TrayLark 桌面快捷方式」生成新入口。

## 构建与验证

下载源码后，双击 `Start-TrayLark.cmd` 可在本机首次编译并打开程序。修改代码后运行 `build.cmd` 重新构建。Windows x64 便携版无需本地编译。

在 Windows x64 的 PowerShell 中依次执行下列命令。每一步成功后再继续。

```powershell
.\build.cmd
.\tests\test.cmd
.\tools\package.ps1
```

构建工具使用 Windows 自带的 .NET Framework 编译器。测试会在 `build\tests` 下创建临时接收程序和快捷方式，检查参数顺序、代理环境、起始位置、设置迁移及原始文件完整性。测试不会关闭桌面应用，也不验证用户账户、插件加载或实际联网结果。发布脚本将程序、说明、界面示例及许可证打包到 `dist` 并生成 SHA-256 校验文件。

| 文件 | 用途 |
| --- | --- |
| src/Main.xaml、src/TrayLark.app.cs | 界面、卡片、设置与托盘 |
| src/Antigravity.app.cs、src/ShellLink.app.cs | 启动项、参数检查、Windows 快捷方式和监听状态 |
| src/Launch.app.cs、src/Engine.app.cs | 应用启动、进程代理、设置与进程管理 |
| src/Network.app.cs、src/BuildIcon.cs | 出口查询、四站延迟与图标生成 |

发布包中的 `docs\preview.png`、`docs\settings.png` 和 `docs\guide.png` 由程序的 `--poster` 模式渲染，使用示例图标与路径。运行中的程序会优先读取各客户端已安装的图标。

本项目由社区独立开发，与所列客户端厂商无隶属关系。项目代码以 [MIT 许可](LICENSE) 发布。
