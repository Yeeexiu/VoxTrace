# 声迹 VoxTrace · Windows x64 正式版

基于 [Breeze TTS 2](https://github.com/breezeblue-ai/breeze-tts) 的非官方中文桌面工作台。支持声音设计、参考录音、角色库、多版本生成、历史配置和实时音频可视化。

## 从压缩包启动

1. 使用 Windows 10/11 x64 和支持 CUDA 12.8 的 NVIDIA 显卡及驱动。按上游要求准备至少 12 GB 显存。预留至少 25 GB 可用空间，系统临时目录也需有足够空间。
2. 将整个 ZIP 解压到可写的短路径，例如 D:\VoxTrace。不要单独移动 EXE。需要 .NET Framework 4.8、[WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) 和 [VC++ x64 运行库](https://aka.ms/vs/17/release/vc_redist.x64.exe)。无需预装 Python 或 Git。正式版未签名，请先核对发布者和 SHA256。
3. 阅读 desktop/MODEL-LICENSE.txt。双击 VoxTrace.exe，同意许可后开始配置。首次需要访问 PyPI、download.pytorch.org、Hugging Face 及其文件服务。准备完毕会自动打开工作台。下载速度取决于网络。
4. 已有对应模型时可先将完整模型目录放入 breeze-tts/checkpoints/Breeze-TTS-2，确保 config.json 和 audio_tokenizer 直接在此目录下。固定模型版本为 3e28c5151381a722f1d8661b4118c298caa77aa4。模型页面 https://huggingface.co/BreezeBlue/Breeze-TTS-2
5. 记录和角色存放在 outputs，偏好设置保存在当前用户的 LocalAppData/VoxTraceStudio。升级前备份 outputs。不要将使用过的目录直接分享。服务仅监听本机 127.0.0.1 的 17860 端口。生成或下载时请勿关闭窗口。
6. 启动失败可查看 desktop/backend.log，检查网络、空间、驱动和端口，退出后重新打开。可用任务管理器查看 GPU 显存占用。若日志提示缺少 SoX，部分使用 SoX 的处理需要另装该工具。此版本未在其他物理机上验证，建议先小范围测试。

## 授权

应用源码遵循 Apache-2.0，详见 LICENSE 与 NOTICE。模型和本地生成内容仅限研究及非商业使用，商业用途需要 BreezeBlue 另行书面许可。请在获得授权后使用参考声音，禁止冒充和欺诈。此项目与原作者无隶属或官方认可关系。

## 从源码构建

Windows x64 上安装 Python 3.12 和 pip，使用系统 .NET Framework 4.x 编译器。在仓库根目录执行 python desktop/build.py。脚本下载并校验 CPython、pip 和 WebView2 SDK，构建 SoX Python 封装的 wheel，输出 dist/VoxTrace-Windows-x64.zip。再次构建前移走旧的 dist/VoxTrace。GitHub Releases 只上传新构建的 ZIP 和校验值，勿上传模型、个人数据或缓存。

## 预设角色与发布

首次在空角色库中启动时会导入六个合成角色。删除或重命名后不会自动恢复。desktop/presets 中的语音由 Breeze TTS 2 在本地根据文字描述生成，属于模型输出，仅供研究和非商业用途，详见 desktop/MODEL-LICENSE.txt。

发布 Windows 包时，构建脚本会将 GitHub 仓库地址写入「关于」。依次读取 VOXTRACE_REPOSITORY、GITHUB_REPOSITORY 及本仓库的 GitHub origin。手动发布时可设置 VOXTRACE_REPOSITORY 为 owner/repo。发布前确认链接指向声迹项目。

## 角色迁移

进入「使用角色 → 角色管理」，点击某个角色旁的「导出」或顶部的「导出全部」。ZIP 包含角色名称、参考录音、录音原文、音色描述及已保存的种子，不含生成记录。请只分享有权分享的录音。另一台电脑上点「导入角色」选择原 ZIP，无需解压。每包最多 500 个角色、256 MB。相同角色自动跳过，同名不同内容会追加编号。也可选择 WAV 音频，试听并填写名称与准确原文后保存。

## 对话与历史记录

右上角点击 English 或中文切换界面语言，重启后会保留选择。

「单人配音」每次选择一个角色。打开「角色管理」点星标收藏，收藏的角色会排在前面。

「对话模式」可为每句选择不同角色，调整顺序，最多 100 句。草稿保存在本机。单句重生成会换种子，其他句子的结果保留。所有句子生成后可选句间停顿，点击「合并试听」并下载整段 WAV。草稿引用本地历史音频，删除历史后需要重新生成对应台词。

生成按钮旁可选择加速策略。自动档参考可用显存和句长，节省显存逐条运行，批量优先最多同时处理 4 条。批量推理失败时尝试逐条生成。批次内共用起始种子，单独复用配置可能生成不同的音频。短句批量运行有时更慢。

历史记录按批次归组。多选支持勾选整组或展开后选择单个版本，全选应用于全部筛选结果。下载 ZIP 仅含 WAV，单包上限 256 MB。批量删除先确认，再移动至本地回收站。

## 托盘与通知

双击系统托盘图标显示主界面。右键打开菜单，选择点击关闭键时退出或最小化到托盘，默认退出。桌面版通过 Windows 托盘发送完成通知，系统通知设置和勿扰模式可能影响显示。官方构建的托盘菜单可手动检查 GitHub Releases，仅提示正式版更新。发现新版后可打开下载页面，不会自动覆盖本地文件。
