# AxisKit 浏览器展厅

这个单页应用链接桌面版的 Catalog 和 Workspace 视图，使用相同的组件与合成数据。示例在浏览器内运行，审批和远程表格都由内存数据模拟。浏览器首次加载会下载 .NET WebAssembly 运行时，复制示例和日志需要浏览器的剪贴板权限。建议使用宽度至少 960 像素的窗口。

## 本机预览

安装 .NET 10 SDK，在仓库根目录执行以下命令。浏览器宿主独立于桌面解决方案，常规的组件库构建无需安装 WebAssembly 工具。

```sh
dotnet workload install wasm-tools
dotnet publish samples/Gallery.Browser -c Release -o artifacts/browser
python3 -m http.server 8080 --bind 127.0.0.1 --directory artifacts/browser/wwwroot
```

打开 [localhost](http://127.0.0.1:8080/)，等待工作台显示，尝试按 / 搜索，切换主题，旋转场景、选择对象并确认，然后展开日志原文。静态服务器需要以 `application/wasm` 返回 wasm 文件。入口脚本与运行时使用相对路径，支持部署至仓库子目录。

## 发布

[Browser gallery](../../.github/workflows/gallery.yml) 在 main 的相关变更后生成临时预览构件。核对预览后，在 main 分支手动运行同一个工作流并勾选 deploy。部署权限仅提供给发布作业，Pages 只接收浏览器项目发布目录的 wwwroot。

## 字体

Axis Gallery Sans 由 [Noto Sans SC](https://github.com/google/fonts/tree/main/ofl/notosanssc) 的可变字体经 fontTools 子集化、固定 400 和 600 两档字重并重命名而成。字形覆盖展厅及控件所用中文、基本拉丁文和常用标点，任意外部输入可能遇到缺字。更换示例文案后请检查字形。版权及许可见 [SIL OFL 1.1](wwwroot/OFL.txt)，字体仅用于浏览器展厅，不进入组件 NuGet 包。

发布前运行 `python3 samples/Gallery.Browser/fonts.py`，检查桌面示例、浏览器宿主与组件源码中直接书写的可打印字符。工作流也会核对两档字重。该检查不覆盖动态输入、转义生成的字符或排版效果。

如果有缺字，在独立 Python 环境安装 `fonttools`，从上述来源下载可变字体，执行以下命令并提交重新生成的两个 TTF。脚本保留原始许可证信息并重命名子集。

```sh
python3 samples/Gallery.Browser/fonts.py --build 'NotoSansSC[wght].ttf'
```
