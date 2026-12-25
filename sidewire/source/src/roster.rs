use std::{
    collections::{BTreeMap, HashSet},
    net::Ipv4Addr as Ip,
    os::windows::io::AsRawSocket,
};
use windows::{
    Win32::{
        Foundation::{CloseHandle, HWND, LPARAM},
        NetworkManagement::IpHelper::*,
        Networking::WinSock::*,
        System::{Com::*, Diagnostics::ToolHelp::*},
        UI::{Accessibility::*, WindowsAndMessaging::*},
    },
    core::BOOL,
};
#[derive(Clone, Copy, PartialEq, Debug)]
pub struct Card {
    pub ip: Ip,
    pub broadcast: Ip,
    pub index: u32,
}
impl Card {
    pub fn allows(&self, ip: Ip) -> bool {
        if self.ip.is_loopback() {
            return ip.is_loopback() && ip == self.broadcast;
        }
        ip.octets()[0] == 26 && ip != self.ip && ip != self.broadcast && ip != Ip::new(26, 0, 0, 0)
    }
    pub fn restrict(&self, s: &impl AsRawSocket, listen: bool) -> anyhow::Result<()> {
        if self.ip.is_loopback() {
            return Ok(());
        }
        let opt = |k, n: u32| unsafe {
            if setsockopt(
                SOCKET(s.as_raw_socket() as usize),
                0,
                k,
                Some(&n.to_ne_bytes()),
            ) != 0
            {
                Err(anyhow::anyhow!("VPN adapter {k} {:?}", WSAGetLastError()))
            } else {
                Ok(())
            }
        };
        // IP_ADD_IFLIST uses host byte order, IP_UNICAST_IF uses network byte order.
        if listen {
            opt(IP_IFLIST, 1)?;
            opt(IP_ADD_IFLIST, self.index)
        } else {
            opt(IP_UNICAST_IF, self.index.to_be())
        }
    }
    pub fn detect() -> Option<Self> {
        unsafe {
            let mut len = 0;
            let flags = GAA_FLAG_SKIP_ANYCAST | GAA_FLAG_SKIP_MULTICAST | GAA_FLAG_SKIP_DNS_SERVER;
            GetAdaptersAddresses(AF_INET.0 as u32, flags, None, None, &mut len);
            if len == 0 {
                return None;
            }
            let mut buf = vec![0u64; (len as usize).div_ceil(8)];
            let mut p = buf.as_mut_ptr().cast::<IP_ADAPTER_ADDRESSES_LH>();
            if GetAdaptersAddresses(AF_INET.0 as u32, flags, None, Some(p), &mut len) != 0 {
                return None;
            }
            while let Some(a) = p.as_ref() {
                p = a.Next;
                if a.OperStatus.0 != 1
                    || a.Description.is_null()
                    || !a
                        .Description
                        .to_string()
                        .unwrap_or_default()
                        .to_ascii_lowercase()
                        .contains("radmin vpn")
                {
                    continue;
                }
                let mut q = a.FirstUnicastAddress;
                while let Some(u) = q.as_ref() {
                    q = u.Next;
                    let Some(addr) = u.Address.lpSockaddr.cast::<SOCKADDR_IN>().as_ref() else {
                        continue;
                    };
                    let ip = Ip::from(addr.sin_addr.S_un.S_addr.to_ne_bytes());
                    if ip.octets()[0] != 26 || u.OnLinkPrefixLength > 32 {
                        continue;
                    }
                    let broadcast = Ip::from(
                        u32::from(ip)
                            | (u32::MAX
                                .checked_shr(u.OnLinkPrefixLength as u32)
                                .unwrap_or(0)),
                    );
                    return Some(Self {
                        ip,
                        broadcast,
                        index: a.Anonymous1.Anonymous.IfIndex,
                    });
                }
            }
            None
        }
    }
    // Presence is checked only for addresses shown by the local Radmin client.
    pub fn online(&self, ip: Ip) -> bool {
        unsafe {
            if !self.allows(ip) {
                return false;
            }
            let Ok(h) = IcmpCreateFile() else {
                return false;
            };
            let target = u32::from_ne_bytes(ip.octets());
            let mut buf = [0u32; 64];
            let n = IcmpSendEcho2Ex(
                h,
                None,
                None,
                None,
                u32::from_ne_bytes(self.ip.octets()),
                target,
                b"SW".as_ptr().cast(),
                2,
                None,
                buf.as_mut_ptr().cast(),
                256,
                1100,
            );
            let _ = IcmpCloseHandle(h);
            n > 0 && buf[0] == target && buf[1] == 0
        }
    }
}
#[derive(Default)]
pub struct Roster {
    pub name: String,
    pub visible: bool,
    pub entries: BTreeMap<Ip, (String, Vec<String>)>,
}
struct Find {
    ids: HashSet<u32>,
    handles: Vec<HWND>,
}
unsafe extern "system" fn collect(h: HWND, l: LPARAM) -> BOOL {
    unsafe {
        let f = &mut *(l.0 as *mut Find);
        let mut id = 0;
        GetWindowThreadProcessId(h, Some(&mut id));
        if f.ids.contains(&id) {
            f.handles.push(h)
        }
        BOOL(1)
    }
}
pub fn read(card: Card) -> Roster {
    unsafe {
        let ok = CoInitializeEx(None, COINIT_MULTITHREADED).is_ok();
        let result = inspect(card).unwrap_or_default();
        if ok {
            CoUninitialize()
        }
        result
    }
}
fn inspect(card: Card) -> windows::core::Result<Roster> {
    unsafe {
        let mut f = Find {
            ids: HashSet::new(),
            handles: Vec::new(),
        };
        let snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0)?;
        let mut e = PROCESSENTRY32W {
            dwSize: std::mem::size_of::<PROCESSENTRY32W>() as u32,
            ..Default::default()
        };
        let mut ok = Process32FirstW(snap, &mut e);
        while ok.is_ok() {
            let n = e.szExeFile.iter().position(|c| *c == 0).unwrap_or(260);
            if String::from_utf16_lossy(&e.szExeFile[..n]).eq_ignore_ascii_case("RvRvpnGui.exe") {
                f.ids.insert(e.th32ProcessID);
            }
            ok = Process32NextW(snap, &mut e);
        }
        CloseHandle(snap)?;
        let mut r = Roster::default();
        if f.ids.is_empty() {
            return Ok(r);
        }
        EnumWindows(Some(collect), LPARAM(&mut f as *mut _ as isize))?;
        let api: IUIAutomation = CoCreateInstance(&CUIAutomation, None, CLSCTX_INPROC_SERVER)?;
        let cache = api.CreateCacheRequest()?;
        cache.AddProperty(UIA_AutomationIdPropertyId)?;
        cache.AddProperty(UIA_NamePropertyId)?;
        for h in f.handles {
            let Ok(root) = api.ElementFromHandle(h) else {
                continue;
            };
            if root.CurrentAutomationId().unwrap_or_default().to_string() != "MainWindow" {
                continue;
            }
            let list =
                root.FindAllBuildCache(TreeScope_Descendants, &api.CreateTrueCondition()?, &cache)?;
            let mut group = String::new();
            let mut name = String::new();
            for i in 0..list.Length()? {
                let item = list.GetElement(i)?;
                let k = item.CachedAutomationId()?.to_string();
                let text = || {
                    item.CachedName()
                        .unwrap_or_default()
                        .to_string()
                        .chars()
                        .filter(|c| {
                            !c.is_control()
                                && !matches!(c,'\u{202a}'..='\u{202e}'|'\u{2066}'..='\u{2069}')
                        })
                        .take(96)
                        .collect::<String>()
                };
                if k.ends_with(".userInfoWidget.LAlias") {
                    r.name = text()
                }
                if !k.contains(".pageNetworksTree") {
                    continue;
                }
                r.visible = true;
                if k.ends_with(".NetworkWidget.NetworkName") {
                    group = text()
                }
                if k.ends_with(".CNodeWidget") {
                    name.clear()
                }
                if k.ends_with(".CNodeWidget.NodeName") {
                    name = text()
                }
                if k.ends_with(".CNodeWidget.AddressWidget") && r.entries.len() < 256 {
                    if let Some(ip) = text()
                        .split(|c: char| !c.is_ascii_digit() && c != '.')
                        .filter_map(|s| s.parse::<Ip>().ok())
                        .find(|ip| card.allows(*ip))
                    {
                        let (_, groups) = r.entries.entry(ip).or_insert_with(|| {
                            (
                                if name.is_empty() {
                                    ip.to_string()
                                } else {
                                    name.clone()
                                },
                                vec![],
                            )
                        });
                        if !group.is_empty() && !groups.contains(&group) {
                            groups.push(group.clone())
                        }
                    }
                }
            }
            if r.visible {
                break;
            }
        }
        Ok(r)
    }
}
