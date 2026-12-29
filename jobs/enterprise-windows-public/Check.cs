using System;
using System.Windows.Controls;

partial class Workspace {
    [STAThread]
    static void Main() {
        string translated = "新建聊天";
        var button = new Button();
        BindAndCheck(button, ref translated);
    }

    static void BindAndCheck(Button button, ref string initial) {
        var host = new Workspace();
        string label = initial;
        host.BindDesktopCopy(button, ContentControl.ContentProperty, () => label);
        if (!Equals(button.Content, initial)) throw new InvalidOperationException("Initial copy");
        label = "New chat";
        host.desktopLanguageChange.Refresh();
        if (!Equals(button.Content, label)) throw new InvalidOperationException("Refreshed copy");
        Console.WriteLine("ENTERPRISE_WINDOWS_PUBLIC_LOCALE_PASS");
    }
}
