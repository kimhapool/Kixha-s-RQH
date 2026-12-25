//! A single fixed-size WebView buffer. The script owns it until it asks us to
//! flush, then waits for the write receipt before reusing any of its bytes.
use anyhow::{Result, ensure};
use webview2_com::Microsoft::Web::WebView2::Win32::*;
use windows::core::{Interface, w};
use wry::WebViewExtWindows;
pub fn setup(view: &wry::WebView) -> Result<ICoreWebView2SharedBuffer> {
    unsafe {
        let env: ICoreWebView2Environment12 = view.environment().cast()?;
        let web: ICoreWebView2_17 = view.webview().cast()?;
        let buffer = env.CreateSharedBuffer(1048576)?;
        web.PostSharedBufferToScript(
            &buffer,
            COREWEBVIEW2_SHARED_BUFFER_ACCESS_READ_WRITE,
            w!("0"),
        )?;
        Ok(buffer)
    }
}
pub fn read(buffer: &ICoreWebView2SharedBuffer, len: usize) -> Result<Vec<u8>> {
    unsafe {
        ensure!(len > 0 && len <= 1048576, "length");
        let stream = buffer.OpenStream()?;
        let mut bytes = vec![0u8; len];
        let mut n = 0;
        stream
            .Read(bytes.as_mut_ptr().cast(), len as u32, Some(&mut n))
            .ok()?;
        ensure!(n == len as u32, "short buffer");
        Ok(bytes)
    }
}
