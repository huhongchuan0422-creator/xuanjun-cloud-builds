# 企业桌面钱包收银界面检查

[公开检查源码](../../../jobs/windows-client-pages/CheckoutViews.cs)使用企业版原生 WPF 界面方法。只注入页面样例数据，没有客户账户、在线核价和支付操作。打开方式走购买对话框分支。没有从已安装的企业服务页开始操作。

| 业务 | 1140×806 | 806×525 | 窄窗底部 | 窄窗单选 |
| --- | --- | --- | --- | --- |
| 专利 | [宽窗](patent-1140-open.png) | [窄窗](patent-806-open.png) | [滚到底](patent-806-bottom.png) | [选券](patent-806-coupon.png) |
| 软著 | [宽窗](copyright-1140-open.png) | [窄窗](copyright-806-open.png) | [滚到底](copyright-806-bottom.png) | [选券](copyright-806-coupon.png) |
| 商标 | [宽窗](trademark-1140-open.png) | [窄窗](trademark-806-open.png) | [滚到底](trademark-806-bottom.png) | [选券](trademark-806-coupon.png) |
| GEO | [宽窗](geo-1140-open.png) | [窄窗](geo-806-open.png) | [滚到底](geo-806-bottom.png) | [选券](geo-806-coupon.png) |
| 维护 | [宽窗](maintenance-1140-open.png) | [窄窗](maintenance-806-open.png) | [滚到底](maintenance-806-bottom.png) | [选券](maintenance-806-coupon.png) |
| 增席 | [宽窗](seat_add-1140-open.png) | [窄窗](seat_add-806-open.png) | [滚到底](seat_add-806-bottom.png) | [选券](seat_add-806-coupon.png) |

[原作业](https://github.com/huhongchuan0422-creator/xuanjun-cloud-builds/actions/runs/52462408814)验证窗口归属、单选、预留行切换后位置、取消或关闭、遮罩移除、原视图保留。按钮中心用命中测试核对，取消和关闭用 WPF 点击事件。确认付款未点击。

[尺寸与控件位置](measurements.json) · [36 张图的文件信息与摘要](index.json)

宽窗初态没有可用抵扣，选券画面另用可用券样本，两个样本的内容高度不能直接比较。增席按整期单价与剩余天数折算金额分开显示。系统缩放、真实安装、实际服务入口、定稿逐像素一致性和独立验收均未在这项检查中确认。
