using System;
using System.Net;
using System.Windows;

internal static class UnifiedDesktopEntry
{
    [STAThread]
    public static int Main()
    {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        var app = new Application();
        var workspace = Workspace.CreateWithGeneralLogin();
        workspace.Title = "玄钧AI新";
        workspace.UseUnifiedProjectChatNavigation = true;
        workspace.ShowUnifiedWalletEcv = true;
        workspace.ConfirmSettingsSignOut = true;
        workspace.UseUnifiedSettingsLayout = true;
        workspace.ShowCollaborationTab = true;
        // Prepare the original view on this window without changing the visible login.
        workspace.EnsureEnterpriseShell();
        return app.Run(workspace);
    }
}
