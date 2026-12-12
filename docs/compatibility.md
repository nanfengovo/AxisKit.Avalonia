# 目标框架、裁剪与 NativeAOT

`AxisKit.Core`、`AxisKit.Avalonia` 与 `AxisKit.Hosting` 的 NuGet 包均包含 `net8.0`、`net10.0` 两组程序集。只用无头逻辑时引用 Core。桌面项目引用 Avalonia 包即可，NuGet 会引入对应的 Core 依赖。Gallery 与单元测试项目仍使用 .NET 10，构建整个解决方案请用 .NET 10 SDK。

## 已验证的边界

| 检查 | .NET 8 | .NET 10 |
| --- | --- | --- |
| macOS arm64 本地 SDK | 8.0.420 | 10.0.203 |
| Release 编译与分析器 | 通过 | 通过 |
| 独立程序从本地 NuGet 源还原并运行 | 通过 | 通过 |
| ILLink 裁剪应用及其包依赖，使用已安装的共享运行时 | 通过 | 通过 |
| ILLink 将三个库的所有成员纳入分析 | 通过 | 通过 |
| Linux x64 自包含裁剪及启动 | 通过 | 通过 |
| Linux x64 NativeAOT 编译及启动 | 通过 | 通过 |

[Linux 验证记录](https://github.com/nanfengovo/AxisKit.Avalonia/actions/workflows/build.yml) 对应 .NET 8 和 10 的 Headless 消费程序。可查看 [构建工作流](../.github/workflows/build.yml) 中对应提交的 `trim` 和 `aot` 作业。macOS 上验证了共享运行时与独立包消费。其他平台、桌面窗口系统、GPU 后端、字体渲染与完整宿主的运行情况需要分别验证。

三个库声明 `IsTrimmable=true`、`IsAotCompatible=true`，开启裁剪、AOT 和单文件分析器，并将编译警告作为错误处理。宿主仍需实测自己的入口、模板和目标平台。详见 [.NET Native AOT 库兼容性](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/#aot-compatibility-analyzers)。

## 复现

安装 .NET 8 和 .NET 10 SDK、Bash 与 unzip。Ubuntu 上的原生编译还需 clang、zlib1g-dev，macOS 上需要 Xcode 命令行工具。首次还原需要访问 NuGet。脚本使用 Avalonia.Headless，不需要桌面会话。

在仓库根目录按需要运行以下命令。每个模式都会先打包，再在各自的 SDK 下运行独立消费程序。

```bash
bash scripts/compatibility/run.sh packages
bash scripts/compatibility/run.sh link
bash scripts/compatibility/run.sh trim
bash scripts/compatibility/run.sh aot
```

| 模式 | 额外检查 |
| --- | --- |
| `packages` | 检查三个包的两组 DLL。消费端引用 AxisKit.Avalonia 和 AxisKit.Hosting，并通过传递依赖使用 AxisKit.Core |
| `link` | 直接调用对应 SDK 的 ILLink，两轮分别以应用入口、应用入口加三个库的全部成员为根，每轮都运行输出程序。共享框架保持原样。SDK 8 与其标准 ILLink 目标一致，跳过未解析的可选程序集引用。完整验证还应执行 trim 和 aot |
| `trim` | 用 `PublishTrimmed=true`、`TrimMode=full` 对当前平台做自包含发布。将三个库列为 `TrimmerRootAssembly`，对所有成员进行分析，并验证默认反射 JSON 序列化已关闭 |
| `aot` | 用 `PublishAot=true` 为当前平台生成原生程序，执行后检查 `RuntimeFeature.IsDynamicCodeSupported` 为 false。只以应用实际使用的代码为入口 |

脚本在临时目录中生成 SDK 选择文件、包源映射和消费项目，单独指定 NuGet 包目录。AxisKit 包仅从本次生成的包源还原，其他依赖可复用现有包缓存。脚本退出时清理临时产物。源码直接构建和独立包消费两种路径互为补充。

[验证程序](../scripts/compatibility/Program.cs) 加载编译后的 AXAML 主题，创建无头窗口，检查纯文本会话初始化、模板展开、必填校验、AG-UI 工具参数展示、拒绝审批后的结构化回复、A2UI 文本和无效更新回滚。每轮成功会打印 `PASS`。其中一项失败会以非零状态退出。

## 编写兼容代码

- .NET 8 的 JSON 解析器缺少 `AllowDuplicateProperties`。该目标在解析后逐层检查对象，包括数组里的对象和转义后同名的键。两个目标都保留 16 层深度限制。工具参数预览使用 `JsonElement.WriteTo`，避免依赖运行时反射发现类型。
- 宿主优先使用明确的 `x:DataType` 与编译绑定，避免按字符串扫描或实例化组件。参见 [Avalonia 原生 AOT 部署说明](https://docs.avaloniaui.net/docs/deployment/native-aot)。
- 将完整库作为根能检查消费示例没有调用的代码，但会保留更多成员。应同时运行只从实际入口出发的检查。参见 [.NET 库裁剪验证方法](https://learn.microsoft.com/en-us/dotnet/core/deploying/trimming/prepare-libraries-for-trimming)。
- 为实际应用及目标平台重复发布和交互测试，特别关注第三方控件、自定义模板与反射序列化。出现警告时请定位调用链，参考 [Native AOT 警告处理](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/fixing-warnings)。
