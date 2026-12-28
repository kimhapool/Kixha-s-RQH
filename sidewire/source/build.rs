fn main() {
    println!("cargo:rerun-if-changed=sidewire.ico");
    println!("cargo:rerun-if-changed=Sidewire.manifest");
    winresource::WindowsResource::new()
        .set_icon("sidewire.ico")
        .set_manifest_file("Sidewire.manifest")
        .set("FileDescription", "Sunken NAS")
        .set("CompanyName", "Kixha")
        .set("ProductName", "Sunken NAS")
        .compile()
        .unwrap();
}
