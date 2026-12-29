using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;

sealed class EnterpriseWindowActions
{
    static readonly HashSet<string> SafeButtons = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "查看", "查看详情", "预览", "下一页", "上一页", "展开", "收起", "放大", "缩小",
        "View", "View details", "Preview", "Next page", "Previous page", "Expand", "Collapse", "Zoom in", "Zoom out",
        "查看结果", "打开预览", "显示详情", "返回上一页", "前往下一页", "目录", "大纲", "概览",
        "View results", "Open preview", "Show details", "Go back", "Go forward", "Contents", "Outline", "Overview"
    };
    static readonly HashSet<string> SafeText = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "搜索", "搜索框", "查找", "查找文本", "筛选", "筛选条件", "搜索关键词",
        "Search", "Search box", "Search term", "Find", "Find text", "Filter", "Filter text"
    };
    static readonly HashSet<string> DraftText = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "草稿", "编辑草稿", "草稿正文", "草稿编辑器", "Draft", "Edit draft", "Draft text", "Draft editor"
    };
    static readonly HashSet<string> SafeTabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "主页", "概览", "目录", "大纲", "详情", "预览", "结果", "搜索结果",
        "Home", "Overview", "Contents", "Outline", "Details", "Preview", "Results", "Search results"
    };
    internal static bool IsNavigationLabel(string label)
    {
        return SafeButtons.Contains(label) || SafeTabs.Contains(label) ||
            label == "向上滚动" || label == "向下滚动";
    }
    static readonly string[] Sensitive = {
        "密码", "验证码", "密钥", "账号", "身份证", "资金", "支付", "付款", "充值", "转账", "订单",
        "购买", "提交", "发送", "删除", "上传", "登录", "口令", "授权", "银行", "账单", "钱包",
        "password", "secret", "credential", "token", "verification", "payment", "pay ", "purchase",
        "bank", "wallet", "invoice", "transfer", "checkout", "submit", "send", "delete", "upload",
        "sign in", "log in", "account", "order", "passphrase", "passcode", "credit card",
        "出生日期", "社会保障", "收款", "退款", "银行卡", "证件", "转发", "发布", "发送给", "联系人"
    };
    static readonly string[] FrameSensitive = {
        "无痕", "無痕", "隐私浏览", "隱私瀏覽", "私密浏览", "私密瀏覽", "Incognito", "InPrivate", "Private Browsing",
        "密码", "验证码", "恢复密钥", "访问密钥", "私钥", "支付确认", "付款确认", "转账确认", "银行卡号", "身份证号",
        "账户凭据", "应急访问", "安全桌面", "windows security", "password", "passcode", "passphrase", "security code",
        "verification code", "api key", "access key", "recovery key", "private key", "credit card number", "confirm payment"
    };

    enum Operation { Invoke, Select, Search, Draft, ScrollUp, ScrollDown }

    sealed class Option
    {
        public int[] Id;
        public string Label;
        public Operation Kind;
        public AutomationElement Element;
        public NativePoint? ComputerPoint;
        public bool IsText { get { return Kind == Operation.Search || Kind == Operation.Draft; } }
    }

    readonly IntPtr target;
    readonly int process;
    readonly long started;
    readonly object gate = new object();
    int stopped;
    int[] rootIdentity;
    List<Option> options = new List<Option>();
    long observed;
    EnterpriseWindowCapture.ScreenBounds observedBounds;

    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr hWnd);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr hWnd, out uint affinity);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPhysicalPoint(NativePoint point);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int processId);
    [StructLayout(LayoutKind.Sequential)]
    struct NativePoint { public int X, Y; }

    public EnterpriseWindowActions(IntPtr hwnd)
    {
        int pid;
        if (hwnd == IntPtr.Zero || GetWindowThreadProcessId(hwnd, out pid) == 0 || GetAncestor(hwnd, 2) != hwnd)
            throw new ArgumentException("请选择有效的顶层窗口。", "hwnd");
        target = hwnd;
        process = pid;
        started = Started(pid);
        if (started == 0) throw new ArgumentException("无法确认窗口所属进程。", "hwnd");
    }

    public void Stop()
    {
        Interlocked.Exchange(ref stopped, 1);
    }

    public string Read()
    {
        lock (gate) {
            options.Clear();
            try {
                var root = BoundRoot(false);
                if (root == null || !EnterpriseWindowCapture.PhysicalBounds(target, out observedBounds)) return Refuse();
                rootIdentity = root.GetRuntimeId();
                options = UniqueOptions(root).Take(24).ToList();
                foreach (var item in options) item.Element = null;
                if (!StillBound(false)) { options.Clear(); return Refuse(); }
                observed = Stopwatch.GetTimestamp();
                return options.Count == 0 ? "已读取所选窗口。没有可安全操作的控件。"
                    : "已读取所选窗口。\n" + String.Join("\n", options.Select((item, i) =>
                        (i + 1) + ". " + (item.IsText ? "输入：" : "按钮：") + item.Label));
            } catch (Exception ex) {
                options.Clear();
                if (!Expected(ex)) throw;
                return "已拒绝：无法读取所选窗口的控件。";
            }
        }
    }

    public int ResolveComputerAction(string kind, int x, int y, int width, int height, int scrollY)
    {
        lock (gate) {
            if ((kind != "click" && kind != "input" && kind != "scroll") ||
                (kind == "scroll" && scrollY == 0) || options.Count == 0 ||
                Stopwatch.GetTimestamp() - observed > 45L * Stopwatch.Frequency ||
                x < 0 || x >= width || y < 0 || y >= height) return 0;
            try {
                EnterpriseWindowCapture.ScreenBounds currentBounds, desktop;
                var root = BoundRoot(true);
                if (!EnterpriseWindowCapture.DesktopBounds(out desktop) || width != desktop.Width || height != desktop.Height ||
                    root == null || !EnterpriseWindowCapture.PhysicalBounds(target, out currentBounds) ||
                    !observedBounds.Same(currentBounds)) return 0;
                var point = new NativePoint { X = desktop.Left + x, Y = desktop.Top + y };
                var optionsAtPoint = UniqueOptions(root).Where(item => ComputerKind(item.Kind, kind, scrollY) &&
                    AtPoint(item, point)).ToArray();
                if (optionsAtPoint.Length != 1) return 0;
                var match = optionsAtPoint[0];
                if (kind == "input") {
                    object pattern;
                    if (!match.Element.TryGetCurrentPattern(ValuePattern.Pattern, out pattern) ||
                        ((ValuePattern)pattern).Current.Value != String.Empty) return 0;
                }
                int index = options.FindIndex(item => item.Kind == match.Kind && item.Label == match.Label &&
                    item.Id.SequenceEqual(match.Id));
                if (index < 0 || !StillBound(true) || !EnterpriseWindowCapture.PhysicalBounds(target, out currentBounds)
                    || !observedBounds.Same(currentBounds)) return 0;
                options[index].ComputerPoint = point;
                return index + 1;
            } catch (Exception ex) {
                if (!Expected(ex)) throw;
                return 0;
            }
        }
    }

    static bool ComputerKind(Operation operation, string kind, int scrollY)
    {
        if (kind == "click") return operation == Operation.Invoke || operation == Operation.Select;
        if (kind == "input") return operation == Operation.Search || operation == Operation.Draft;
        return scrollY < 0 ? operation == Operation.ScrollUp : operation == Operation.ScrollDown;
    }

    public bool CanShareFrame()
    {
        lock (gate) {
            try {
                return BoundRoot(true) != null && FrameSurfaceSafe(target, process, CancellationToken.None) && StillBound(true);
            } catch (Exception ex) {
                if (!Expected(ex)) throw;
                return false;
            }
        }
    }

    internal static bool FrameSurfaceSafe(IntPtr window, int pid, CancellationToken token)
    {
        try {
            var root = AutomationElement.FromHandle(window);
            if (root == null || !SafeFrameElement(root, pid)) return false;
            var walker = TreeWalker.RawViewWalker;
            var pending = new Stack<AutomationElement>();
            var first = walker.GetFirstChild(root);
            if (first != null) pending.Push(first);
            long limit = Stopwatch.GetTimestamp() + 3L * Stopwatch.Frequency;
            for (int count = 0; pending.Count > 0; count++) {
                if (count == 1800 || Stopwatch.GetTimestamp() >= limit || token.IsCancellationRequested)
                    return false;
                var element = pending.Pop();
                var sibling = walker.GetNextSibling(element);
                if (sibling != null) pending.Push(sibling);
                if (element.Current.IsOffscreen) continue;
                if (!SafeFrameElement(element, pid)) return false;
                var child = walker.GetFirstChild(element);
                if (child != null) pending.Push(child);
            }
            return !token.IsCancellationRequested;
        } catch (Exception ex) {
            if (!Expected(ex)) throw;
            return false;
        }
    }

    public string Execute(int option, string text, bool confirmed)
    {
        lock (gate) {
            if (!confirmed) return "已拒绝：请先确认本次操作。";
            if (option < 1 || option > options.Count ||
                Stopwatch.GetTimestamp() - observed > 45L * Stopwatch.Frequency)
                return "已拒绝：控件清单已失效，请重新读取。";
            var requested = options[option - 1];
            options.Clear();
            bool invalid = requested.Kind == Operation.Draft ? !AllowedDraftText(text) :
                requested.IsText ? !AllowedText(text) : text != null;
            if (invalid) return "已拒绝：仅支持本步所需的非敏感搜索、筛选或草稿文字。";
            bool dispatched = false;
            try {
                var root = BoundRoot(true);
                if (root == null || !FrameSurfaceSafe(target, process, CancellationToken.None) || !StillBound(true)) return Refuse();
                // The confirmed number, action, text label and UIA identity must still agree.
                var actual = UniqueOptions(root).Take(24).ElementAtOrDefault(option - 1);
                if (actual == null || actual.Kind != requested.Kind || actual.Label != requested.Label ||
                    !actual.Id.SequenceEqual(requested.Id))
                    return "已拒绝：控件清单或顺序已变化，请重新读取。";
                if (!Exposed(actual) || !StillBound(true))
                    return "已拒绝：控件已变化、被遮挡或窗口不在前台，请重新读取。";
                EnterpriseWindowCapture.ScreenBounds currentBounds;
                if (requested.ComputerPoint.HasValue && (!AtPoint(actual, requested.ComputerPoint.Value)
                    || !EnterpriseWindowCapture.PhysicalBounds(target, out currentBounds) || !observedBounds.Same(currentBounds)))
                    return "已拒绝：截图对应的控件位置已变化，请重新读取。";
                if (actual.IsText) {
                    object value;
                    if (!actual.Element.TryGetCurrentPattern(ValuePattern.Pattern, out value)) return Refuse();
                    var input = (ValuePattern)value;
                    if (input.Current.IsReadOnly || !StillBound(true)) return Refuse();
                    if ((actual.Kind == Operation.Draft || requested.ComputerPoint.HasValue) && input.Current.Value != String.Empty)
                        return actual.Kind == Operation.Draft ? "已拒绝：草稿已有内容，请在原窗口自行编辑。"
                            : "已拒绝：输入框已有内容，请在原窗口自行编辑。";
                    if (!StillBound(true)) return Refuse();
                    dispatched = true;
                    input.SetValue(text);
                    if (!StillBound(true) || !SameText(input.Current.Value, text))
                        return "执行结果未确认：请回看窗口核对，不要自动重试。";
                    return "已执行：" + actual.Label + "。已在本机核对输入。";
                }
                var action = OperationFor(actual);
                if (action == null || !StillBound(true)) return Refuse();
                dispatched = true;
                action();
                return "已执行：" + actual.Label + "。请回看窗口核对结果。";
            } catch (Exception ex) {
                if (!Expected(ex)) throw;
                return dispatched ? "执行结果未确认：请回看窗口核对。" : Refuse();
            }
        }
    }

    AutomationElement BoundRoot(bool foreground)
    {
        if (!StillBound(foreground)) return null;
        var root = AutomationElement.FromHandle(target);
        if (root == null || !SafeElement(root)) return null;
        var id = root.GetRuntimeId();
        return id == null || (rootIdentity != null && !id.SequenceEqual(rootIdentity)) ? null : root;
    }

    bool StillBound(bool foreground)
    {
        int actual;
        uint affinity;
        var popup = GetLastActivePopup(target);
        return Volatile.Read(ref stopped) == 0 && IsWindow(target) && IsWindowVisible(target) && IsWindowEnabled(target)
            && !IsIconic(target) && (popup == target || popup == IntPtr.Zero || !IsWindowVisible(popup))
            && GetAncestor(target, 2) == target && GetWindowDisplayAffinity(target, out affinity) && affinity == 0
            && GetWindowThreadProcessId(target, out actual) != 0 && actual == process && Started(actual) == started
            && (!foreground || GetForegroundWindow() == target)
            && Volatile.Read(ref stopped) == 0;
    }

    bool SafeElement(AutomationElement element)
    {
        return SafeElement(element, process);
    }

    static bool SafeElement(AutomationElement element, int pid)
    {
        var info = element.Current;
        return info.ProcessId == pid && !info.IsPassword && !SensitiveName(info.Name)
            && !SensitiveName(info.HelpText) && !SensitiveName(info.AutomationId);
    }

    static bool SafeFrameElement(AutomationElement element, int pid)
    {
        var info = element.Current;
        if (info.ProcessId != pid || info.IsPassword) return false;
        return !FrameSensitive.Any(term => ContainsTerm(info.Name, term) || ContainsTerm(info.HelpText, term)
            || ContainsTerm(info.AutomationId, term));
    }

    static bool ContainsTerm(string value, string term)
    {
        return !String.IsNullOrEmpty(value) && value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    IEnumerable<AutomationElement> Elements(AutomationElement root)
    {
        var walker = TreeWalker.ControlViewWalker;
        var stack = new Stack<AutomationElement>();
        var first = walker.GetFirstChild(root);
        if (first != null) stack.Push(first);
        long limit = Stopwatch.GetTimestamp() + 3L * Stopwatch.Frequency;
        for (int count = 0; stack.Count > 0 && Volatile.Read(ref stopped) == 0; count++) {
            if (count == 1200 || Stopwatch.GetTimestamp() >= limit)
                throw new InvalidOperationException("Control list exceeded its traversal limit.");
            var current = stack.Pop();
            var sibling = walker.GetNextSibling(current);
            if (sibling != null) stack.Push(sibling);
            if (!SafeElement(current) || current.Current.IsOffscreen) continue;
            yield return current;
            var child = walker.GetFirstChild(current);
            if (child != null) stack.Push(child);
        }
    }

    IEnumerable<Option> UniqueOptions(AutomationElement root)
    {
        var candidates = new List<Option>();
        foreach (var element in Elements(root)) candidates.AddRange(Describe(element));
        if (Volatile.Read(ref stopped) == 0) candidates.AddRange(ScrollOptions(root));
        // Rebuild this list immediately before execution so a newly duplicated name is also refused.
        return candidates.GroupBy(item => item.Label, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() == 1).Select(group => group.Single());
    }

    static IEnumerable<Option> Describe(AutomationElement element)
    {
        var info = element.Current;
        if (!info.IsEnabled || info.IsOffscreen) yield break;
        string name = (info.Name ?? "").Trim();
        object pattern;
        var id = element.GetRuntimeId();
        if (id == null) yield break;
        var type = info.ControlType;
        if ((type == ControlType.Edit || type == ControlType.Document) && (SafeText.Contains(name) || DraftText.Contains(name))
            && element.TryGetCurrentPattern(ValuePattern.Pattern, out pattern) && !((ValuePattern)pattern).Current.IsReadOnly) {
            bool draft = DraftText.Contains(name);
            yield return NewOption(element, id, draft ? "草稿" : name, draft ? Operation.Draft : Operation.Search);
        } else if ((type == ControlType.Button || type == ControlType.Hyperlink) && SafeButtons.Contains(name)
            && element.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) {
            yield return NewOption(element, id, name, Operation.Invoke);
        } else if (type == ControlType.TabItem && SafeTabs.Contains(name) &&
            element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern) && !((SelectionItemPattern)pattern).Current.IsSelected) {
            yield return NewOption(element, id, name, Operation.Select);
        }
        foreach (var scroll in ScrollOptions(element)) yield return scroll;
    }

    static IEnumerable<Option> ScrollOptions(AutomationElement element)
    {
        var info = element.Current;
        var type = info.ControlType;
        if (!info.IsEnabled || info.IsOffscreen || (type != ControlType.Pane && type != ControlType.Document &&
            type != ControlType.List && type != ControlType.Table && type != ControlType.DataGrid && type != ControlType.Window))
            yield break;
        object pattern;
        if (!element.TryGetCurrentPattern(ScrollPattern.Pattern, out pattern)) yield break;
        var state = ((ScrollPattern)pattern).Current;
        if (!state.VerticallyScrollable) yield break;
        var id = element.GetRuntimeId();
        if (id == null) yield break;
        if (state.VerticalScrollPercent > 0) yield return NewOption(element, id, "向上滚动", Operation.ScrollUp);
        if (state.VerticalScrollPercent < 100) yield return NewOption(element, id, "向下滚动", Operation.ScrollDown);
    }

    static Option NewOption(AutomationElement element, int[] id, string label, Operation kind)
    {
        return new Option { Element = element, Id = id, Label = label, Kind = kind };
    }

    bool Exposed(Option option)
    {
        if (!StillBound(true) || !SafeElement(option.Element)) return false;
        var r = option.Element.Current.BoundingRectangle;
        if (r.IsEmpty || r.Width < 2 || r.Height < 2 || double.IsInfinity(r.Left) || double.IsInfinity(r.Top) ||
            double.IsInfinity(r.Width) || double.IsInfinity(r.Height)) return false;
        var point = new NativePoint { X = (int)(r.Left + r.Width / 2), Y = (int)(r.Top + r.Height / 2) };
        return AtPoint(option, point);
    }

    bool AtPoint(Option option, NativePoint point)
    {
        if (!StillBound(true) || !option.Element.Current.BoundingRectangle.Contains(new Point(point.X, point.Y)))
            return false;
        var hitWindow = WindowFromPhysicalPoint(point);
        if (hitWindow == IntPtr.Zero || GetAncestor(hitWindow, 2) != target) return false;
        var hit = AutomationElement.FromPoint(new Point(point.X, point.Y));
        for (int i = 0; hit != null && i < 20 && SafeElement(hit); i++, hit = TreeWalker.RawViewWalker.GetParent(hit)) {
            var id = hit.GetRuntimeId();
            if (id != null && id.SequenceEqual(option.Id)) return true;
        }
        return false;
    }

    static Action OperationFor(Option option)
    {
        object pattern;
        switch (option.Kind) {
            case Operation.Invoke:
                return option.Element.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)
                    ? (Action)(() => ((InvokePattern)pattern).Invoke()) : null;
            case Operation.Select:
                return option.Element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern)
                    ? (Action)(() => ((SelectionItemPattern)pattern).Select()) : null;
            default:
                var amount = option.Kind == Operation.ScrollUp ? ScrollAmount.LargeDecrement : ScrollAmount.LargeIncrement;
                return option.Element.TryGetCurrentPattern(ScrollPattern.Pattern, out pattern) && ((ScrollPattern)pattern).Current.VerticallyScrollable
                    ? (Action)(() => ((ScrollPattern)pattern).Scroll(ScrollAmount.NoAmount, amount)) : null;
        }
    }

    internal static bool AllowedText(string text)
    {
        if (String.IsNullOrWhiteSpace(text) || text.Length > 80 || SensitiveName(text)) return false;
        if (text.Count(Char.IsDigit) > 5) return false;
        return text.All(c => Char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.');
    }

    internal static bool AllowedDraftText(string text)
    {
        if (String.IsNullOrWhiteSpace(text) || text.Length > 240 || SensitiveName(text)
            || text.Count(Char.IsDigit) > 5) return false;
        const string punctuation = " .,_-!?:;，。！？：；、（）()《》\n";
        return text.All(c => Char.IsLetterOrDigit(c) || punctuation.IndexOf(c) >= 0);
    }

    static bool SameText(string value, string expected)
    {
        return value != null && value.Replace("\r\n", "\n") == expected.Replace("\r\n", "\n");
    }

    static bool SensitiveName(string name)
    {
        return !String.IsNullOrEmpty(name) && Sensitive.Any(word => name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
    }

    static string Refuse()
    {
        return "已拒绝：所选窗口不可用、已停止，或当前不在授权窗口。";
    }

    static long Started(int pid)
    {
        try { using (var p = Process.GetProcessById(pid)) return p.StartTime.ToUniversalTime().Ticks; }
        catch (ArgumentException) { return 0; }
        catch (InvalidOperationException) { return 0; }
        catch (System.ComponentModel.Win32Exception) { return 0; }
    }

    static bool Expected(Exception error)
    {
        return error is ElementNotAvailableException || error is ElementNotEnabledException
            || error is InvalidOperationException || error is UnauthorizedAccessException
            || error is ArgumentException || error is COMException || error is NotSupportedException;
    }
}
