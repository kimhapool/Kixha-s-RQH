fn main() {
    println!("cargo:rerun-if-changed=sar.ico");
    winresource::WindowsResource::new()
        .set_icon("sar.ico")
        .set("ProductName", "Sunken ARchive")
        .set("FileDescription", "Sunken ARchive")
        .set("CompanyName", "Kixha")
        .compile()
        .unwrap();
}
