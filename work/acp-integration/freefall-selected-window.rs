    /// Read only the explicitly selected top-level window. The host owns user
    /// consent and must drop this capture instance when consent is revoked.
    pub fn grab_selected_window(&mut self, hwnd: isize) -> Result<Frame, String> {
        let target = self.target.ok_or("capture: selected window is not bound")?;
        let authorized = || {
            // A menu, sibling or popup is a different capture target.
            let foreground = unsafe { GetForegroundWindow() };
            foreground == probe::hwnd(hwnd)
                && probe::windows().into_iter()
                    .any(|(handle, window)| handle == hwnd && window.owner == target && window.on_screen)
        };
        if hwnd <= 0 || !authorized() {
            self.streams.clear();
            return Err("capture: selected window is not active".into());
        }
        self.streams.retain(|handle, _| *handle == hwnd);
        let image = self.window_image(hwnd)?.clone();
        if !authorized() {
            self.streams.clear();
            return Err("capture: selected window changed".into());
        }
        self.encode(image, Some(target))
    }

