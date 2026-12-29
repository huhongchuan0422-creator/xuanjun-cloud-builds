
use std::io::{self, Write};
use freefall_windows::win;
use freefall_client_core::privacy::TargetBinding;

fn run() -> Result<(), String> {
    let args: Vec<_> = std::env::args().collect();
    if args.len() != 4 { return Err("window binding required".into()); }
    let hwnd: isize = args[1].parse().map_err(|_| "invalid handle")?;
    let pid: u32 = args[2].parse().map_err(|_| "invalid pid")?;
    let start_time: u64 = args[3].parse().map_err(|_| "invalid creation time")?;
    if hwnd <= 0 || pid == 0 || start_time == 0 || win::probe::start_time(pid) != Some(start_time) {
        return Err("invalid window binding".into());
    }
    win::init()?;
    let mut capture = win::capture::WinCapture::new(Some(TargetBinding{pid,start_time}))?;
    let frame = capture.grab_selected_window(hwnd)?;
    drop(capture);
    io::stdout().lock().write_all(&frame.jpeg).map_err(|_| "output closed".into())
}
fn main() {
    if let Err(reason) = run() {
        eprintln!("{}",reason);
        std::process::exit(2);
    }
}
