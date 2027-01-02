#if UNIFIED
using System;
using System.Threading.Tasks;
using System.Windows.Input;

partial class Workspace {
    sealed partial class CenterSession {
        internal bool Renewing;
        internal DateTime NextActivityRenewalUtc;

        internal bool ApplyActivityRenewal(CenterSessionStore.Entry before,
                                             CenterSessionStore.Entry after, DateTime now) {
            if (RememberedLogin != before || Id != before.Account || before.ExpiresUtc <= now ||
                after == null || after.Account != Id || after.Token != before.Token ||
                after.Csrf != before.Csrf || after.ExpiresUtc <= before.ExpiresUtc) return false;
            jar.Add(CenterSessionStore.Origin, after.Cookie());
            RememberedLogin = after;
            return true;
        }
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e) {
        base.OnPreviewKeyDown(e);
        if (!e.IsRepeat) RenewOnForegroundInput();
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e) {
        base.OnPreviewMouseDown(e);
        RenewOnForegroundInput();
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e) {
        base.OnPreviewMouseWheel(e);
        RenewOnForegroundInput();
    }

    // Only actual input can start a renewal. Activation, timers and refreshes never do.
    async void RenewOnForegroundInput() {
        var active = session;
        if (!useStandaloneLogin || !IsActive || active == null || active.Renewing) return;
        var saved = active.RememberedLogin;
        var now = DateTime.UtcNow;
        if (saved == null || saved.ExpiresUtc <= now || now < active.NextActivityRenewalUtc ||
            saved.ExpiresUtc - now > TimeSpan.FromHours(720) - TimeSpan.FromMinutes(1)) return;
        int generation = loginGeneration;
        active.Renewing = true;
        active.NextActivityRenewalUtc = now.AddMinutes(1);
        try {
            // Keep the response cookie separate until the window still owns this login.
            var candidate = new CenterSession();
            bool refused = false;
            try {
                await Task.Run(() => candidate.Resume(saved));
            } catch (CenterSession.Expired) {
                refused = true;
            }
            if (session != active || generation != loginGeneration || !IsLoaded) return;
            if (refused) {
                // A refusal of session_resume alone does not prove that the login expired.
                await RefreshAccount(true);
                return;
            }
            now = DateTime.UtcNow;
            var renewed = candidate.RememberedLogin;
            if (!active.ApplyActivityRenewal(saved, renewed, now)) return;
            var store = StoredCenterSession();
            var current = store.Read(now, saved.Account);
            if (current != null && current.Token == saved.Token && current.Csrf == saved.Csrf &&
                current.ExpiresUtc < renewed.ExpiresUtc) store.Save(renewed, now);
        } catch (Exception) {
            // Connectivity failures keep the last verified lease until its own deadline.
        } finally {
            active.Renewing = false;
        }
    }
}
#endif
