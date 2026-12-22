# 来源与署名

桌面版署名为费可。版本为 1.5.0。

## 上游代码

- 项目为 [Frostfox12/wx-grab](https://github.com/Frostfox12/wx-grab)。
- 参考提交为 [d22f7a42548da017ff107bb7e00da8738440d238](https://github.com/Frostfox12/wx-grab/commit/d22f7a42548da017ff107bb7e00da8738440d238)。
- 上游版权声明为 Copyright (c) 2026 wx-grab contributors。完整的 MIT 许可文本保留在 [LICENSE](LICENSE) 中。

## 桌面版改动

`程序/monitor.ps1` 由上游 `wx_grab.ps1` 改编，增加了只读检测、窗口归属检查、进程退出联动和固定事件代码。桌面版另有 WPF 界面、画面识别、自动关闭详情、拆开延时、离线测试及构建脚本。发布包内的图标由构建脚本绘制，界面预览由本地 XAML 渲染。

本项目不含微信客户端安装程序、聊天数据或第三方红包封面。再分发时请保留许可证和上游版权声明。

