using System;
using System.IO;
using System.Linq;
using System.Windows.Controls;

partial class Workspace {
    [STAThread]
    static void Main(string[] args) {
        var lines = File.ReadAllLines(args[0]);
        var width = lines[0].Split('|').Length;
        var rows = lines.Skip(1).Select(line => line.Split('|')).ToArray();
        if (width != 24 || rows.Length != 21 || rows.Any(row => row.Length != width || row.Any(String.IsNullOrWhiteSpace)))
            throw new InvalidOperationException("Unexpected navigation resource dimensions or missing copy");

        var byLocale = rows.ToDictionary(row => row[0], StringComparer.OrdinalIgnoreCase);
        var host = new Workspace();
        var chat = new Button();
        var management = new TextBlock();
        var current = byLocale["zh-cn"];
        host.BindDesktopCopy(chat, ContentControl.ContentProperty, () => current[1]);
        host.BindDesktopCopy(management, TextBlock.TextProperty, () => current[3]);
        if (!Equals(chat.Content, "新建聊天") || management.Text != "企业管理")
            throw new InvalidOperationException("Initial enterprise navigation copy");

        foreach (var row in rows.Concat(new[] { byLocale["zh-cn"] })) {
            current = row;
            host.desktopLanguageChange.Refresh();
            if (!Equals(chat.Content, row[1]) || management.Text != row[3])
                throw new InvalidOperationException("Navigation locale failed: " + row[0]);
        }
        Console.WriteLine("ENTERPRISE_WINDOWS_NAVIGATION_LOCALES_PASS " + rows.Length);
    }
}
