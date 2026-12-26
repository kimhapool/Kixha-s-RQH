use super::*;
pub fn bytes(n: u64) -> String {
    if n < 1024 {
        return format!("{n} B");
    }
    let mut v = n as f64;
    for u in ["KB", "MB", "GB", "TB", "PB"] {
        v /= 1024.;
        if v < 1024. {
            return format!("{v:.1} {u}");
        }
    }
    format!("{n} B")
}
fn rgb(c: u32) -> Color32 {
    Color32::from_rgb((c >> 16) as u8, (c >> 8) as u8, c as u8)
}
#[derive(Copy, Clone)]
struct Colors {
    paper: Color32,
    rail: Color32,
    text: Color32,
    dim: Color32,
    line: Color32,
    active: Color32,
    blue: Color32,
    hover: Color32,
}
fn palette(d: bool) -> Colors {
    let [paper, rail, text, dim, line, active, blue, hover] = if d {
        [
            0x191e29, 0x121721, 0xf1f5ff, 0xb1bdd1, 0x303847, 0x233e68, 0x8cbaff, 0x252d3c,
        ]
    } else {
        [
            0xffffff, 0xf3f6fb, 0x192337, 0x52647d, 0xe1e7f0, 0xdfeaff, 0x2059cd, 0xeff4fb,
        ]
    }
    .map(rgb);
    Colors {
        paper,
        rail,
        text,
        dim,
        line,
        active,
        blue,
        hover,
    }
}
fn font(n: f32) -> FontId {
    FontId::proportional(n)
}
fn strong(n: f32) -> FontId {
    FontId::new(n, FontFamily::Name("Strong".into()))
}
fn text(ui: &Ui, x: f32, y: f32, s: &str, f: FontId, c: Color32) {
    ui.painter().text(pos2(x, y), Align2::LEFT_CENTER, s, f, c);
}
fn glyph(ui: &Ui, x: f32, y: f32, s: &str, n: f32, c: Color32) {
    ui.painter()
        .text(pos2(x, y), Align2::CENTER_CENTER, s, font(n), c);
}
fn trim_text(ui: &Ui, x: f32, y: f32, w: f32, s: &str, c: Color32) -> bool {
    let mut job = eg::text::LayoutJob::simple_singleline(s.into(), font(14.), c);
    job.wrap.max_width = w.max(8.);
    job.wrap.max_rows = 1;
    job.wrap.break_anywhere = true;
    let g = ui.painter().layout_job(job);
    let cut = g.elided;
    ui.painter().galley(pos2(x, y - g.size().y / 2.), g, c);
    cut
}
pub fn setup(ctx: &eg::Context) {
    let mut f = FontDefinitions::default();
    egui_phosphor::add_to_fonts(&mut f, egui_phosphor::Variant::Regular);
    let dir = PathBuf::from(std::env::var_os("WINDIR").unwrap_or_else(|| "C:\\Windows".into()))
        .join("Fonts");
    let mut normal = vec![];
    let mut bold = vec![];
    for (file, list) in [("segoeui.ttf", &mut normal), ("seguisb.ttf", &mut bold)] {
        if let Ok(bytes) = fs::read(dir.join(file)) {
            f.font_data
                .insert(file.into(), FontData::from_owned(bytes).into());
            list.push(file.into())
        }
    }
    for (file, list) in [("malgun.ttf", &mut normal), ("malgunbd.ttf", &mut bold)] {
        if let Ok(bytes) = fs::read(dir.join(file)) {
            f.font_data
                .insert(file.into(), FontData::from_owned(bytes).into());
            list.push(file.into())
        }
    }
    normal.insert(1.min(normal.len()), "phosphor".into());
    bold.insert(1.min(bold.len()), "phosphor".into());
    normal.extend(
        f.families[&FontFamily::Proportional]
            .iter()
            .filter(|s| *s != "phosphor")
            .cloned(),
    );
    bold.extend(normal.clone());
    f.families.insert(FontFamily::Name("Strong".into()), bold);
    f.families.insert(FontFamily::Proportional, normal);
    ctx.set_fonts(f);
    ctx.style_mut(|s| {
        s.text_styles.insert(TextStyle::Body, font(14.));
        s.text_styles.insert(TextStyle::Button, font(14.));
        s.text_styles.insert(TextStyle::Heading, strong(19.));
        s.spacing.interact_size.y = 30.;
        s.spacing.item_spacing = vec2(6., 6.);
        s.spacing.button_padding = vec2(12., 5.);
        s.animation_time = 0.10;
    });
}
fn logo(ui: &Ui, tex: &TextureHandle, x: f32, y: f32, n: f32) {
    ui.painter().image(
        tex.id(),
        Rect::from_center_size(pos2(x, y), vec2(n, n)),
        Rect::from_min_max(Pos2::ZERO, pos2(1., 1.)),
        Color32::WHITE,
    );
}
fn tool(ui: &mut Ui, icon: &str, title: &str, width: f32, solid: bool, p: Colors) -> Response {
    let (r, res) = ui.allocate_exact_size(
        vec2(width, if title.is_empty() { 31. } else { 36. }),
        Sense::click(),
    );
    let hot = res.hovered() || res.has_focus();
    let bg = if solid {
        if res.is_pointer_button_down_on() {
            rgb(0x1746af)
        } else if hot {
            rgb(0x1a54d1)
        } else {
            rgb(0x2463eb)
        }
    } else if hot {
        p.hover
    } else {
        Color32::TRANSPARENT
    };
    ui.painter().rect_filled(r, 7, bg);
    if res.has_focus() {
        ui.painter()
            .rect_stroke(r.expand(1.), 7, (1., p.blue), StrokeKind::Outside);
    }
    let ink = if solid { Color32::WHITE } else { p.text };
    let center = r.center();
    let w = if title.is_empty() {
        0.
    } else {
        ui.painter()
            .layout_no_wrap(title.into(), strong(14.), ink)
            .size()
            .x
            + 7.
    };
    glyph(
        ui,
        center.x - w / 2.,
        center.y,
        icon,
        20.,
        if solid {
            ink
        } else if hot {
            p.blue
        } else {
            p.dim
        },
    );
    if !title.is_empty() {
        text(
            ui,
            center.x - w / 2. + 17.,
            center.y,
            title,
            strong(14.),
            ink,
        )
    }
    res.on_hover_cursor(CursorIcon::PointingHand)
}
fn button(ui: &mut Ui, title: &str, primary: bool) -> Response {
    let mut btn = Button::new(RichText::new(title).font(strong(14.)))
        .min_size(vec2(78., 34.))
        .corner_radius(6);
    if primary {
        btn = btn.fill(rgb(0x245fe3)).stroke(Stroke::NONE);
        return ui
            .scope(|ui| {
                ui.visuals_mut().override_text_color = Some(Color32::WHITE);
                ui.add(btn)
            })
            .inner
            .on_hover_cursor(CursorIcon::PointingHand);
    }
    ui.add(btn).on_hover_cursor(CursorIcon::PointingHand)
}
fn file_icon(ui: &Ui, tex: &TextureHandle, row: &Row, x: f32, y: f32, p: Colors) {
    if row.dir {
        let a = ui.painter();
        let rect = |dx, dy, w, h| Rect::from_min_size(pos2(x + dx, y + dy), vec2(w, h));
        a.rect_filled(rect(-10., -8., 10., 6.), 2, rgb(0xe49a21));
        a.rect_filled(rect(-10., -6., 20., 14.), 2, rgb(0xeaaa31));
        a.rect_filled(rect(-10., -4., 20., 12.), 2, rgb(0xffc34c));
        a.rect_filled(rect(-9., -4., 18., 1.), 1, rgb(0xffdc8a));
    } else if row.lower.ends_with(".sar") {
        logo(ui, tex, x, y, 22.)
    } else {
        let (icon, col) = match row.lower.rsplit('.').next().unwrap_or("") {
            "png" | "jpg" | "jpeg" | "webp" | "gif" | "svg" | "bmp" => {
                (ic::FILE_IMAGE, rgb(0x9470dc))
            }
            "pdf" => (ic::FILE_PDF, rgb(0xe35051)),
            "mp4" | "mov" | "avi" | "mkv" => (ic::FILE_VIDEO, rgb(0xda688a)),
            "wav" | "ogg" | "mp3" | "flac" => (ic::FILE_AUDIO, rgb(0x269886)),
            "rs" | "js" | "json" | "html" | "py" | "css" | "toml" => (ic::FILE_CODE, rgb(0x278bb9)),
            "txt" | "md" | "doc" | "docx" | "hwp" | "hwpx" => (ic::FILE_TEXT, p.blue),
            "zip" | "rar" | "7z" => (ic::FILE_ZIP, p.dim),
            _ => (ic::FILE, p.dim),
        };
        glyph(ui, x, y, icon, 22., col)
    }
}
impl App {
    fn rail(&mut self, ctx: &eg::Context, p: Colors) {
        SidePanel::left("rail")
            .resizable(false)
            .exact_width(188.)
            .frame(
                Frame::NONE
                    .fill(p.rail)
                    .inner_margin(Margin::symmetric(12, 0)),
            )
            .show(ctx, |ui| {
                let (r, _) =
                    ui.allocate_exact_size(vec2(ui.available_width(), 76.), Sense::hover());
                logo(ui, &self.logo, r.left() + 23., r.center().y, 37.);
                text(
                    ui,
                    r.left() + 50.,
                    r.center().y - 9.,
                    "SAR",
                    strong(23.),
                    p.text,
                );
                text(
                    ui,
                    r.left() + 51.,
                    r.center().y + 14.,
                    "Sunken ARchive",
                    font(12.),
                    p.dim,
                );
                let h = ui.available_height();
                ScrollArea::vertical()
                    .id_salt("places")
                    .max_height((h - 83.).max(180.))
                    .show(ui, |ui| {
                        ui.spacing_mut().item_spacing.y = 2.;
                        for group in 0..2 {
                            ui.add_space(if group == 0 { 2. } else { 15. });
                            let (r, _) = ui.allocate_exact_size(
                                vec2(ui.available_width(), 30.),
                                Sense::hover(),
                            );
                            text(
                                ui,
                                r.left() + 12.,
                                r.center().y,
                                if group == 0 {
                                    "바로 가기"
                                } else {
                                    "내 PC"
                                },
                                strong(12.),
                                p.dim,
                            );
                            let mut targets = vec![];
                            if group == 0 {
                                for (name, icon, path) in &self.places {
                                    targets.push((name.to_string(), *icon, path.clone()))
                                }
                            } else {
                                for d in &self.drives {
                                    targets.push((
                                        format!(
                                            "디스크 ({})",
                                            d.display().to_string().trim_end_matches('\\')
                                        ),
                                        ic::HARD_DRIVE,
                                        d.clone(),
                                    ))
                                }
                            }
                            for (name, icon, path) in targets {
                                let (r, res) = ui.allocate_exact_size(
                                    vec2(ui.available_width(), 35.),
                                    Sense::click(),
                                );
                                let sel = self.archive.is_none() && self.cwd == path;
                                if sel || res.hovered() || res.has_focus() {
                                    ui.painter().rect_filled(
                                        r,
                                        7,
                                        if sel { p.active } else { p.paper },
                                    );
                                }
                                glyph(
                                    ui,
                                    r.left() + 22.,
                                    r.center().y,
                                    icon,
                                    19.,
                                    if sel { p.blue } else { p.dim },
                                );
                                text(
                                    ui,
                                    r.left() + 43.,
                                    r.center().y,
                                    &name,
                                    if sel { strong(14.) } else { font(14.) },
                                    if sel { p.blue } else { p.text },
                                );
                                if res.on_hover_cursor(CursorIcon::PointingHand).clicked() {
                                    self.go(path)
                                }
                            }
                        }
                    });
                if let Some((free, total)) = self.free.filter(|v| v.1 > 0) {
                    let r = ui.max_rect();
                    let y = r.bottom() - 58.;
                    let x = r.left() + 10.;
                    let drive = self
                        .cwd
                        .components()
                        .next()
                        .map(|s| s.as_os_str().to_string_lossy().to_string())
                        .unwrap_or_default();
                    glyph(ui, x + 8., y, ic::HARD_DRIVE, 17., p.dim);
                    text(ui, x + 24., y, &drive, strong(13.), p.text);
                    let mut bar = Rect::from_min_size(pos2(x, y + 16.), vec2(r.width() - 20., 5.));
                    ui.painter().rect_filled(bar, 3, p.line);
                    bar.set_width(bar.width() * (1. - free.min(total) as f32 / total as f32));
                    ui.painter().rect_filled(
                        bar,
                        3,
                        if free < total / 20 {
                            rgb(0xe59a38)
                        } else {
                            p.blue
                        },
                    );
                    text(
                        ui,
                        x,
                        y + 37.,
                        &format!("{} 사용 가능", bytes(free)),
                        font(12.),
                        p.dim,
                    )
                }
            });
    }
    fn toolbar(&mut self, ctx: &eg::Context, p: Colors) {
        TopBottomPanel::top("actions")
            .frame(
                Frame::NONE
                    .fill(p.paper)
                    .inner_margin(Margin::symmetric(16, 10)),
            )
            .show(ctx, |ui| {
                ui.horizontal(|ui| {
                    ui.spacing_mut().item_spacing.x = 4.;
                    let arc = self.archive.is_some();
                    let actions = if arc {
                        [Action::Extract, Action::Create, Action::Test, Action::Open]
                    } else {
                        [Action::Create, Action::Extract, Action::Test, Action::Open]
                    };
                    for (i, a) in actions.into_iter().enumerate() {
                        let (icon, title, key) = match a {
                            Action::Create => (ic::ARCHIVE, "압축하기", "Ctrl+N"),
                            Action::Extract => (ic::ARROWS_OUT_SIMPLE, "압축 풀기", "Ctrl+E"),
                            Action::Test => (ic::SHIELD_CHECK, "검사", "Ctrl+T"),
                            Action::Open => (ic::FOLDER_OPEN, "열기", "Ctrl+O"),
                        };
                        if tool(
                            ui,
                            icon,
                            title,
                            if i == 0 {
                                114.
                            } else if i == 1 {
                                104.
                            } else {
                                78.
                            },
                            i == 0,
                            p,
                        )
                        .on_hover_text(format!("{}  {key}", a.title()))
                        .clicked()
                        {
                            self.action(a)
                        }
                    }
                    ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                        if tool(ui, ic::QUESTION, "", 32., false, p)
                            .on_hover_text("도움말  F1")
                            .clicked()
                        {
                            self.dialog = Some(Dialog::Help)
                        }
                        if tool(
                            ui,
                            if self.dark { ic::SUN } else { ic::MOON },
                            "",
                            32.,
                            false,
                            p,
                        )
                        .on_hover_text("화면 테마 전환")
                        .clicked()
                        {
                            self.dark = !self.dark;
                            if let Some(file) = config() {
                                let _ = fs::create_dir_all(file.parent().unwrap());
                                let _ = fs::write(file, if self.dark { "dark" } else { "light" });
                            }
                            ctx.request_repaint()
                        }
                        if arc
                            && tool(ui, ic::X, "", 32., false, p)
                                .on_hover_text("압축 파일 닫기")
                                .clicked()
                        {
                            self.archive = None;
                            self.refresh()
                        }
                    });
                });
                ui.add_space(3.);
                ui.horizontal(|ui| {
                    ui.spacing_mut().item_spacing.x = 3.;
                    for (i, (icon, hint, enabled)) in [
                        (
                            ic::ARROW_LEFT,
                            "뒤로",
                            self.archive.is_some() || !self.back.is_empty(),
                        ),
                        (
                            ic::ARROW_RIGHT,
                            "앞으로",
                            self.archive.is_none() && !self.forward.is_empty(),
                        ),
                        (
                            ic::ARROW_UP,
                            "상위 폴더",
                            self.archive.is_some() || self.cwd.parent().is_some(),
                        ),
                        (ic::ARROWS_CLOCKWISE, "새로 고침  F5", true),
                    ]
                    .into_iter()
                    .enumerate()
                    {
                        if ui
                            .add_enabled_ui(enabled, |ui| {
                                tool(ui, icon, "", 29., false, p).on_hover_text(hint)
                            })
                            .inner
                            .clicked()
                        {
                            match i {
                                0 => self.history(true),
                                1 => self.history(false),
                                2 => self.up(),
                                _ => self.refresh(),
                            }
                        }
                    }
                    ui.add_space(4.);
                    let search = (ui.available_width() * 0.27).clamp(125., 221.);
                    let w = ui.available_width() - search - 10.;
                    let arc = self.archive.is_some();
                    let address = Frame::NONE
                        .fill(if arc { p.active } else { p.paper })
                        .corner_radius(6)
                        .stroke((1., p.line))
                        .inner_margin(Margin::symmetric(8, 3));
                    address.show(ui, |ui| {
                        ui.set_width(w - 18.);
                        ui.set_height(26.);
                        ui.label(
                            RichText::new(if arc { ic::PACKAGE } else { ic::FOLDER })
                                .size(18.)
                                .color(if arc { p.blue } else { p.dim }),
                        );
                        if arc {
                            let (r, res) = ui.allocate_exact_size(
                                vec2(ui.available_width(), 26.),
                                Sense::click(),
                            );
                            let a = self.archive.as_ref().unwrap();
                            trim_text(
                                ui,
                                r.left() + 3.,
                                r.center().y,
                                r.width() - 6.,
                                &format!("{}  /  {}", filename(&a.path), a.prefix),
                                p.blue,
                            );
                            if res.on_hover_text(&self.address).clicked() {
                                ctx.copy_text(self.address.clone());
                                self.message("경로를 복사했습니다")
                            }
                        } else {
                            let resp = ui.add_sized(
                                [ui.available_width(), 26.],
                                TextEdit::singleline(&mut self.address)
                                    .id(Id::new("address"))
                                    .font(font(14.))
                                    .frame(false)
                                    .margin(Margin::symmetric(4, 3)),
                            );
                            if resp.lost_focus() {
                                if ui.input(|i| i.key_pressed(Key::Enter)) {
                                    let path = self.cwd.join(self.address.trim().trim_matches('"'));
                                    if path.is_file() {
                                        self.request(path, Action::Open)
                                    } else if let Ok(abs) = path.canonicalize() {
                                        self.go(PathBuf::from(
                                            abs.to_string_lossy().trim_start_matches(r"\\?\"),
                                        ))
                                    } else {
                                        self.error("해당 경로를 찾을 수 없습니다")
                                    }
                                }
                                self.address = self.cwd.display().to_string();
                            }
                        }
                    });
                    ui.add_space(3.);
                    address.fill(p.paper).show(ui, |ui| {
                        ui.set_width(search - 18.);
                        ui.set_height(26.);
                        ui.label(RichText::new(ic::MAGNIFYING_GLASS).size(18.).color(p.dim));
                        let has = !self.search.is_empty();
                        let res = ui.add_sized(
                            [ui.available_width() - if has { 23. } else { 0. }, 26.],
                            TextEdit::singleline(&mut self.search)
                                .frame(false)
                                .font(font(14.))
                                .margin(Margin::symmetric(2, 3))
                                .id(Id::new("search"))
                                .hint_text("이 폴더 검색"),
                        );
                        if res.changed() {
                            self.clear();
                            self.generation += 1
                        }
                        if has && ui.add(Button::new(ic::X).frame(false).small()).clicked() {
                            self.search.clear();
                            self.clear()
                        }
                    });
                });
            });
    }

    fn table(&mut self, ctx: &eg::Context, p: Colors) {
        let query = self.search.to_lowercase();
        let filtered: Vec<usize> = self
            .rows
            .iter()
            .enumerate()
            .filter(|(_, r)| r.lower.contains(&query))
            .map(|(i, _)| i)
            .collect();
        let all = !filtered.is_empty() && filtered.len() == self.selection.len();
        let arc = self.archive.is_some();
        if self.job.is_none() && self.dialog.is_none() {
            let (help, find, addr) = ctx.input(|i| {
                (
                    i.key_pressed(Key::F1),
                    i.modifiers.ctrl && i.key_pressed(Key::F),
                    i.modifiers.ctrl && i.key_pressed(Key::L),
                )
            });
            if help {
                self.dialog = Some(Dialog::Help)
            }
            if find {
                ctx.memory_mut(|m| m.request_focus(Id::new("search")))
            }
            if addr && !arc {
                ctx.memory_mut(|m| m.request_focus(Id::new("address")))
            }
            let typing =
                ctx.memory(|m| m.has_focus(Id::new("search")) || m.has_focus(Id::new("address")));
            let keys = ctx.input(|i| i.events.clone());
            for e in keys {
                if let Event::Key {
                    key,
                    pressed: true,
                    modifiers,
                    ..
                } = e
                {
                    if key == Key::Escape {
                        self.search.clear();
                        self.clear();
                        continue;
                    }
                    if typing {
                        continue;
                    }
                    if modifiers.ctrl {
                        match key {
                            Key::A => self.selection = filtered.iter().copied().collect(),
                            Key::C => {
                                ctx.copy_text(
                                    self.selection
                                        .iter()
                                        .map(|&i| {
                                            if let Some(a) = &self.archive {
                                                format!("{}{}", a.prefix, self.rows[i].name)
                                            } else {
                                                self.cwd
                                                    .join(&self.rows[i].name)
                                                    .display()
                                                    .to_string()
                                            }
                                        })
                                        .collect::<Vec<_>>()
                                        .join("\r\n"),
                                );
                                self.message("경로를 복사했습니다")
                            }
                            Key::N => self.action(Action::Create),
                            Key::E => self.action(Action::Extract),
                            Key::O => self.action(Action::Open),
                            Key::T => self.action(Action::Test),
                            _ => {}
                        }
                    } else {
                        match key {
                            Key::Enter => {
                                if let Some(i) = self.selection.first().copied() {
                                    self.activate(i);
                                    ctx.request_repaint();
                                    return;
                                }
                            }
                            Key::Backspace => {
                                self.up();
                                ctx.request_repaint();
                                return;
                            }
                            Key::F5 => {
                                self.refresh();
                                ctx.request_repaint();
                                return;
                            }
                            Key::ArrowDown | Key::ArrowUp if !filtered.is_empty() => {
                                let pos = self
                                    .anchor
                                    .and_then(|k| filtered.iter().position(|&v| v == k))
                                    .map(|i| {
                                        if key == Key::ArrowDown {
                                            (i + 1).min(filtered.len() - 1)
                                        } else {
                                            i.saturating_sub(1)
                                        }
                                    })
                                    .unwrap_or(0);
                                let k = filtered[pos];
                                self.scroll = Some(k);
                                self.anchor = Some(k);
                                if !modifiers.shift {
                                    self.selection.clear()
                                }
                                self.selection.insert(k);
                            }
                            _ => {}
                        }
                    }
                }
            }
        }
        TopBottomPanel::bottom("status")
            .frame(
                Frame::NONE
                    .fill(p.paper)
                    .inner_margin(Margin::symmetric(18, 0)),
            )
            .show(ctx, |ui| {
                let (r, _) =
                    ui.allocate_exact_size(vec2(ui.available_width(), 37.), Sense::hover());
                let y = r.center().y;
                ui.painter().hline(r.x_range(), r.top(), (1., p.line));
                let size = self
                    .selection
                    .iter()
                    .map(|&i| self.rows[i].size)
                    .sum::<u64>();
                let label = if !self.selection.is_empty() {
                    format!(
                        "{}개 항목     /     {}개 선택     {}",
                        filtered.len(),
                        self.selection.len(),
                        if self.selection.iter().any(|&i| self.rows[i].dir) {
                            String::new()
                        } else {
                            bytes(size)
                        }
                    )
                } else {
                    format!("{}개 항목", filtered.len())
                };
                text(
                    ui,
                    r.left(),
                    y,
                    &label,
                    font(13.),
                    if self.selection.is_empty() {
                        p.dim
                    } else {
                        p.blue
                    },
                );
                let tail = if let Some(a) = &self.archive {
                    format!(
                        "{}   SAR     {} 원본",
                        if a.pw.is_empty() {
                            ic::PACKAGE
                        } else {
                            ic::LOCK_KEY
                        },
                        bytes(a.total)
                    )
                } else {
                    "Sunken ARchive    1.0.0".to_string()
                };
                ui.painter().text(
                    r.right_center(),
                    Align2::RIGHT_CENTER,
                    tail,
                    font(12.),
                    p.dim,
                );
            });
        CentralPanel::default()
            .frame(Frame::NONE.fill(p.paper))
            .show(ctx, |ui| {
                ui.spacing_mut().item_spacing = Vec2::ZERO;
                let bounds = ui.available_rect_before_wrap();
                let w = bounds.width();
                let left = bounds.left();
                let show_type = w >= 690. && !arc || w >= 860.;
                let show_date = w >= 570. || !arc;
                let right = bounds.right() - 24.;
                let size = right - if arc { 98. } else { 0. };
                let kind = size - 191.;
                let date = size
                    - 100.
                    - if show_type { 102. } else { 0. }
                    - if show_date { 152. } else { 0. };
                let (r, _) = ui.allocate_exact_size(vec2(w, 36.), Sense::hover());
                ui.painter().rect_filled(r, 0, p.rail.gamma_multiply(0.72));
                for yy in [r.top(), r.bottom()] {
                    ui.painter().hline(r.x_range(), yy, (1., p.line));
                }
                let check_rect =
                    Rect::from_center_size(pos2(left + 25., r.center().y), vec2(28., 28.));
                let check = ui.interact(check_rect, Id::new("all"), Sense::click());
                glyph(
                    ui,
                    check_rect.center().x,
                    check_rect.center().y,
                    if all {
                        ic::CHECK_SQUARE
                    } else if !self.selection.is_empty() {
                        ic::MINUS
                    } else {
                        ic::SQUARE
                    },
                    18.,
                    if !self.selection.is_empty() || check.hovered() {
                        p.blue
                    } else {
                        p.dim
                    },
                );
                if check.on_hover_text("모두 선택  Ctrl+A").clicked() {
                    self.clear();
                    if !all {
                        self.selection = filtered.iter().copied().collect()
                    }
                }
                for (j, (x, title, visible)) in [
                    (left + 44., "이름", true),
                    (date, "수정한 날짜", show_date),
                    (kind, "유형", show_type),
                    (size - 46., "크기", true),
                    (right - 66., "압축 크기", arc),
                ]
                .into_iter()
                .enumerate()
                {
                    if !visible {
                        continue;
                    }
                    let r2 = Rect::from_min_size(
                        pos2(x - 3., r.top()),
                        vec2(if j == 1 { 112. } else { 68. }, r.height()),
                    );
                    let res = ui.interact(r2, Id::new(("sort", j)), Sense::click());
                    let fg = if res.hovered() || j == self.order {
                        p.blue
                    } else {
                        p.dim
                    };
                    let t = if self.order == j {
                        format!(
                            "{}  {}",
                            title,
                            if self.reverse {
                                ic::CARET_DOWN
                            } else {
                                ic::CARET_UP
                            }
                        )
                    } else {
                        title.into()
                    };
                    text(ui, x, r.center().y, &t, strong(12.), fg);
                    if res.on_hover_cursor(CursorIcon::PointingHand).clicked() {
                        self.reverse = j == self.order && !self.reverse;
                        self.order = j;
                        self.sort();
                        ctx.request_repaint();
                        return;
                    }
                }
                if filtered.is_empty() {
                    let c = ui.available_rect_before_wrap().center();
                    glyph(
                        ui,
                        c.x,
                        c.y - 17.,
                        if query.is_empty() {
                            ic::FOLDER
                        } else {
                            ic::MAGNIFYING_GLASS
                        },
                        38.,
                        p.dim,
                    );
                    glyph(
                        ui,
                        c.x,
                        c.y + 24.,
                        if query.is_empty() {
                            "빈 폴더"
                        } else {
                            "검색 결과 없음"
                        },
                        15.,
                        p.dim,
                    );
                    return;
                }
                let mut open = None;
                let mut menu = None;
                let mut area = ScrollArea::vertical()
                    .auto_shrink([false, false])
                    .id_salt(self.generation);
                if let Some(k) = self.scroll.take()
                    && let Some(n) = filtered.iter().position(|&i| i == k)
                {
                    area = area.vertical_scroll_offset(
                        (n as f32 * 36. - ui.available_height() * 0.5).max(0.),
                    )
                }
                area.show_rows(ui, 36., filtered.len(), |ui, range| {
                    for idx in range {
                        let i = filtered[idx];
                        let row = &self.rows[i];
                        let (r, res) =
                            ui.allocate_exact_size(vec2(ui.available_width(), 36.), Sense::click());
                        let y = r.center().y;
                        let selected = self.selection.contains(&i);
                        if selected || res.hovered() || res.has_focus() {
                            ui.painter().rect_filled(
                                r.shrink2(vec2(5., 1.)),
                                5,
                                if selected { p.active } else { p.hover },
                            );
                        }
                        glyph(
                            ui,
                            left + 25.,
                            y,
                            if selected {
                                ic::CHECK_SQUARE
                            } else {
                                ic::SQUARE
                            },
                            18.,
                            if selected {
                                p.blue
                            } else {
                                p.dim.gamma_multiply(0.65)
                            },
                        );
                        file_icon(ui, &self.logo, row, left + 54., y, p);
                        let cut =
                            trim_text(ui, left + 75., y, date - left - 87., &row.name, p.text);
                        if show_date {
                            let stamp = chrono::DateTime::from_timestamp(row.date, 0)
                                .map(|v| {
                                    v.with_timezone(&chrono::Local)
                                        .format("%Y-%m-%d  %H:%M")
                                        .to_string()
                                })
                                .unwrap_or_default();
                            text(ui, date, y, &stamp, font(13.), p.dim);
                        }
                        if show_type {
                            trim_text(ui, kind, y, 98., &row.kind, p.dim);
                        }
                        if !row.dir {
                            for (x, n) in [(size, row.size), (right, row.packed)]
                                .iter()
                                .take(if arc { 2 } else { 1 })
                            {
                                ui.painter().text(
                                    pos2(*x, y),
                                    Align2::RIGHT_CENTER,
                                    bytes(*n),
                                    font(13.),
                                    p.dim,
                                );
                            }
                        }
                        if res.clicked() || res.secondary_clicked() {
                            let mods = ui.input(|i| i.modifiers);
                            let tick = res
                                .interact_pointer_pos()
                                .is_some_and(|pt| pt.x < left + 41.);
                            if res.secondary_clicked() && selected {
                            } else if mods.shift && self.anchor.is_some() {
                                let a = self.anchor.unwrap();
                                self.selection = filtered
                                    .iter()
                                    .copied()
                                    .filter(|k| (a.min(i)..=a.max(i)).contains(k))
                                    .collect()
                            } else {
                                if !mods.ctrl && !tick {
                                    self.selection.clear()
                                }
                                if !self.selection.insert(i) {
                                    self.selection.remove(&i);
                                }
                                self.anchor = Some(i)
                            }
                            if res.double_clicked() && !tick {
                                open = Some(i)
                            }
                        }
                        res.context_menu(|ui| {
                            ui.set_min_width(130.);
                            if !arc && ui.button("압축하기").clicked() {
                                menu = Some(Action::Create);
                                ui.close_menu()
                            }
                            if arc || row.lower.ends_with(".sar") {
                                if ui.button("압축 풀기").clicked() {
                                    menu = Some(Action::Extract);
                                    ui.close_menu()
                                }
                                if ui.button("검사").clicked() {
                                    menu = Some(Action::Test);
                                    ui.close_menu()
                                }
                            }
                            if ui.button("경로 복사").clicked() {
                                ctx.copy_text(if let Some(a) = &self.archive {
                                    format!("{}{}", a.prefix, row.name)
                                } else {
                                    self.cwd.join(&row.name).display().to_string()
                                });
                                ui.close_menu()
                            }
                        });
                        if cut {
                            res.on_hover_text(&row.name);
                        }
                    }
                });
                if let Some(i) = open {
                    self.activate(i);
                    ctx.request_repaint()
                }
                if let Some(a) = menu {
                    self.action(a)
                }
            });
    }

    fn overlays(&mut self, ctx: &eg::Context, p: Colors) {
        let modal = || {
            Modal::new(Id::new("dialog"))
                .frame(
                    Frame::window(&ctx.style())
                        .fill(p.paper)
                        .inner_margin(22)
                        .corner_radius(14)
                        .stroke((1., p.line)),
                )
                .backdrop_color(Color32::from_black_alpha(76))
        };
        if let Some(j) = &self.job {
            ctx.request_repaint_after(Duration::from_millis(60));
            if ctx.input(|i| i.viewport().close_requested()) {
                ctx.send_viewport_cmd(ViewportCommand::CancelClose);
            }
            modal().show(ctx, |ui| {
                ui.set_width(410.);
                ui.heading(j.mode.title());
                ui.add_space(8.);
                let v = j.meter.lock().unwrap();
                ui.add(Label::new(&v.name).truncate());
                ui.add(
                    ProgressBar::new(if v.total > 0 {
                        (v.done as f64 / v.total as f64) as f32
                    } else {
                        0.
                    })
                    .fill(p.blue)
                    .desired_height(8.),
                );
                ui.horizontal(|ui| {
                    ui.label(if v.total == 0 {
                        "준비 중".to_string()
                    } else {
                        format!(
                            "{} / {}    {:.0}%",
                            bytes(v.done),
                            bytes(v.total),
                            v.done as f64 * 100. / v.total as f64
                        )
                    });
                    ui.with_layout(Layout::right_to_left(Align::Center), |ui| {
                        if button(
                            ui,
                            if j.cancel.load(Ordering::Relaxed) {
                                "취소 중"
                            } else {
                                "취소"
                            },
                            false,
                        )
                        .clicked()
                        {
                            j.cancel.store(true, Ordering::Relaxed)
                        }
                    });
                });
            });
            return;
        }
        if let Some(mut dialog) = self.dialog.take() {
            let mut close = false;
            let mut submit = false;
            let res=modal().show(ctx,|ui|{
                ui.set_width(442.);
                let (title,icon,color)=match &dialog{
                    Dialog::Help=>("Sunken ARchive    1.0.0",ic::INFO,p.blue),
                    Dialog::Msg(t,_,bad)=>(t.as_str(),ic::WARNING_CIRCLE,if *bad{rgb(0xdf5142)}else{p.blue}),
                    Dialog::Form(f)=>(f.mode.title(),match f.mode{Action::Create=>ic::ARCHIVE,Action::Extract=>ic::ARROWS_OUT_SIMPLE,_=>ic::LOCK_KEY},p.blue)
                };
                ui.horizontal(|ui|{ui.label(RichText::new(icon).size(25.).color(color));ui.heading(title);
                    ui.with_layout(Layout::right_to_left(Align::Center),|ui|if tool(ui,ic::X,"",30.,false,p).clicked(){close=true});
                });
                ui.add_space(7.);
                ScrollArea::vertical().max_height(ctx.screen_rect().height()-160.).id_salt("options").auto_shrink([false,true]).show(ui,|ui|{match &mut dialog{
                    Dialog::Help=>{
                        for (a,b) in [("새로 압축","Ctrl + N"),("SAR 열기","Ctrl + O"),("압축 풀기","Ctrl + E"),("무결성 검사","Ctrl + T"),("전체 선택  /  경로 복사","Ctrl + A  /  Ctrl + C"),("주소  /  검색","Ctrl + L  /  Ctrl + F"),("상위 폴더  /  새로 고침","Backspace  /  F5")]{
                            ui.horizontal(|ui|{ui.label(a);ui.with_layout(Layout::right_to_left(Align::Center),|ui|{ui.label(RichText::new(b).color(p.dim));});});
                        }
                        ui.separator();ui.label("파일과 폴더를 창에 끌어 넣으면 압축할 수 있습니다. SAR 안에서 항목을 선택하면 해당 항목만 풀립니다.");
                        ui.label("CMD    sar --help");
                    }
                    Dialog::Msg(_,s,_)=>{ScrollArea::vertical().max_height(160.).show(ui,|ui|{ui.add(Label::new(s.as_str()).wrap());});}
                    Dialog::Form(f)=>{
                        let create=f.mode==Action::Create;
                        if create{
                            ui.horizontal(|ui|{
                                ui.label(RichText::new(format!("선택한 항목  {}",f.items.len())).font(strong(13.)));
                                ui.with_layout(Layout::right_to_left(Align::Center),|ui|{
                                    if ui.small_button("+ 폴더").clicked()&&let Some(v)=rfd::FileDialog::new().set_directory(&self.cwd).pick_folders(){f.items.extend(v)}
                                    if ui.small_button("+ 파일").clicked()&&let Some(v)=rfd::FileDialog::new().set_directory(&self.cwd).pick_files(){f.items.extend(v)}
                                });
                            });
                            Frame::NONE.fill(p.rail).inner_margin(7).corner_radius(6).show(ui,|ui|{
                                ui.set_width(428.);
                                ScrollArea::vertical().max_height(if ctx.screen_rect().height()<535. {32.}else{70.}).show(ui,|ui|{
                                    let mut del=None;
                                    for (i,item) in f.items.iter().enumerate(){
                                        ui.horizontal(|ui|{
                                            ui.label(RichText::new(if item.is_dir(){ic::FOLDER}else{ic::FILE}).color(p.blue).size(17.));
                                            ui.add_sized([361.,21.],Label::new(filename(item)).truncate().halign(Align::Min)).on_hover_text(item.display().to_string());
                                            if ui.small_button(ic::X).clicked(){del=Some(i)}
                                        });
                                    }
                                    if let Some(i)=del{f.items.remove(i);}
                                });
                            });
                        }else{
                            ui.add(Label::new(RichText::new(filename(&f.items[0])).color(p.blue)).truncate());
                            if f.mode==Action::Extract{ui.label(if f.chosen.is_empty(){"전체 압축 풀기".into()}else{format!("{}개 선택 항목만 풀기",f.chosen.len())});}
                        }
                        if create||f.mode==Action::Extract{
                            ui.add_space(3.);ui.label(RichText::new(if create{"파일 이름"}else{"새 폴더 이름"}).font(strong(13.)));
                            ui.add_sized([442.,32.],TextEdit::singleline(&mut f.target).margin(Margin::symmetric(8,6)));
                            ui.horizontal(|ui|{
                                let mut folder=f.folder.display().to_string();
                                if folder.chars().count()>44{folder=format!("…{}",folder.chars().skip(folder.chars().count()-43).collect::<String>())}
                                ui.add_sized([334.,28.],Label::new(RichText::new(folder).size(13.).color(p.dim)).truncate().halign(Align::Min)).on_hover_text(f.folder.display().to_string());
                                if tool(ui,ic::FOLDER_OPEN,"위치 변경",100.,false,p).clicked()&&let Some(d)=rfd::FileDialog::new().set_directory(&f.folder).pick_folder(){f.folder=d}
                            });
                        }
                        if create{
                            ui.add_space(4.);ui.label(RichText::new("압축 수준").font(strong(13.)));
                            ui.horizontal(|ui|{for (i,name) in ["저장만","빠르게","표준","최대"].into_iter().enumerate(){
                                let on=f.level==i as u8;
                                let btn=Button::new(RichText::new(name).color(if on{p.blue}else{p.dim}).font(strong(14.))).fill(if on{p.active}else{p.paper}).stroke((1.,if on{p.blue}else{p.line})).corner_radius(6);
                                if ui.add_sized([106.,32.],btn).clicked(){f.level=i as u8}
                            }});
                            ui.checkbox(&mut f.encrypted,"암호 설정");
                        }
                        if f.encrypted{
                            ui.horizontal(|ui|{
                                let first=ui.add_sized([if create{218.}else{442.},32.],TextEdit::singleline(&mut *f.pw).password(true).hint_text("암호").margin(Margin::symmetric(8,6)));
                                if f.focus{first.request_focus();f.focus=false}
                                if create{ui.add_sized([218.,32.],TextEdit::singleline(&mut *f.confirm).password(true).hint_text("암호 확인").margin(Margin::symmetric(8,6)));}
                            });
                        }
                        if !f.warning.is_empty(){ui.colored_label(rgb(0xe15544),&f.warning);}
                    }
                }
                });
                ui.add_space(8.);
                ui.with_layout(Layout::right_to_left(Align::Center),|ui|{
                    if let Dialog::Form(f)=&mut dialog{
                        if button(ui,match f.mode{Action::Create=>"압축 시작",Action::Extract=>"풀기",_=>"확인"},true).clicked()||ui.input(|i|i.key_pressed(Key::Enter)){
                            let path=f.folder.join(f.target.trim());
                            f.warning=if f.items.is_empty(){"압축할 파일을 추가하세요"}
                            else if f.encrypted&&f.pw.is_empty(){"암호를 입력하세요"}
                            else if f.encrypted&&f.mode==Action::Create&&f.pw!=f.confirm{"암호가 일치하지 않습니다"}
                            else if matches!(f.mode,Action::Create|Action::Extract)&&(f.target.trim().is_empty()||f.target.contains(['/', '\\',':','*','?','<','>','|','"'])||f.target.trim().ends_with('.')){"올바른 이름을 입력하세요"}
                            else if f.mode==Action::Create&&!sar::is_sar(&path){"파일 이름은 .sar로 끝나야 합니다"}
                            else if matches!(f.mode,Action::Create|Action::Extract)&&!path.is_absolute(){"전체 경로를 입력하세요"}
                            else if matches!(f.mode,Action::Create|Action::Extract)&&path.exists(){"같은 이름이 있습니다. 새 경로를 선택하세요"}
                            else{""}.into();
                            if f.warning.is_empty(){if f.mode==Action::Create&&!f.encrypted{f.pw.clear()}submit=true}
                        }
                        if button(ui,"취소",false).clicked(){close=true}
                    }else if button(ui,"확인",true).clicked()||ui.input(|i|i.key_pressed(Key::Enter)){close=true}
                });
            });
            if submit {
                if let Dialog::Form(f) = dialog {
                    self.launch(f);
                    ctx.request_repaint()
                }
            } else if !close && !res.should_close() {
                self.dialog = Some(dialog)
            }
        } else if let Some((msg, time)) = &self.notice {
            if time.elapsed() < Duration::from_secs(4) {
                Area::new(Id::new("notice"))
                    .anchor(Align2::CENTER_BOTTOM, [75., -48.])
                    .order(Order::Foreground)
                    .show(ctx, |ui| {
                        Frame::NONE
                            .fill(rgb(0x173154))
                            .corner_radius(9)
                            .inner_margin(Margin::symmetric(16, 10))
                            .show(ui, |ui| {
                                ui.horizontal(|ui| {
                                    ui.label(
                                        RichText::new(ic::CHECK_CIRCLE)
                                            .size(20.)
                                            .color(rgb(0x6ce9bf)),
                                    );
                                    ui.colored_label(Color32::WHITE, msg);
                                });
                            });
                    });
                ctx.request_repaint_after(Duration::from_millis(200))
            } else {
                self.notice = None
            }
        }
    }
}
impl eframe::App for App {
    fn update(&mut self, ctx: &eg::Context, _: &mut eframe::Frame) {
        let p = palette(self.dark);
        let mut v = if self.dark {
            Visuals::dark()
        } else {
            Visuals::light()
        };
        v.override_text_color = Some(p.text);
        v.panel_fill = p.paper;
        v.window_fill = p.paper;
        v.extreme_bg_color = p.rail;
        v.selection.bg_fill = p.active;
        v.selection.stroke = Stroke::new(1_f32, p.blue);
        v.widgets.inactive.bg_stroke = Stroke::new(1_f32, p.line);
        ctx.set_visuals(v);
        self.poll();
        let had_dialog = self.dialog.is_some();
        if self.dialog.is_none() && self.job.is_none() {
            let drops = ctx.input(|i| {
                i.raw
                    .dropped_files
                    .iter()
                    .filter_map(|f| f.path.clone())
                    .collect::<Vec<_>>()
            });
            if !drops.is_empty() {
                self.input(drops)
            } else if let Some(items) = self.pending.take() {
                self.input(items)
            }
        }
        self.rail(ctx, p);
        self.toolbar(ctx, p);
        self.table(ctx, p);
        if !had_dialog && self.dialog.is_some() {
            ctx.input_mut(|i| {
                i.consume_key(Modifiers::NONE, Key::Enter);
            });
        }
        self.overlays(ctx, p);
        if ctx.input(|i| !i.raw.hovered_files.is_empty())
            && self.dialog.is_none()
            && self.job.is_none()
        {
            let layer = ctx.layer_painter(LayerId::new(Order::Foreground, Id::new("drop")));
            let r = ctx.screen_rect().shrink(10.);
            layer.rect_filled(r, 10, p.active.gamma_multiply(0.96));
            layer.rect_stroke(r, 10, (2., p.blue), StrokeKind::Inside);
            layer.text(
                r.center(),
                Align2::CENTER_CENTER,
                "파일 또는 폴더 놓기",
                strong(22.),
                p.blue,
            );
        }
    }
}
