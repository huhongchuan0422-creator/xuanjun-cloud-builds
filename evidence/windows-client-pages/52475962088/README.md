# 企业桌面登录输入框

两栏提示均沿用 9 DIP 输入内距，另有 1 DIP 边框。六种状态均以 WPF 控件实绘，输入为合成的保留域名及临时字符。无登录请求，无账户访问。仅核输入区，不含整窗或正式安装验收。

|初始|输入邮箱|两栏已填|
|---|---|---|
|![空白](login-fields-empty.png)|![邮箱](login-fields-mail.png)|![两栏已填](login-fields-filled.png)|
|禁用|清除邮箱|全部清除|
|![禁用](login-fields-busy.png)|![清除邮箱](login-fields-mail-cleared.png)|![恢复](login-fields-cleared.png)|

[逐图摘要](index.json) · [控件检查](../../../jobs/windows-client-pages/LoginView.cs) · [云端作业](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52475962088)
