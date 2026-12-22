//! CODA's desktop listening view. The library, audio engine, queue and lyrics
//! stay owned by App, so opening a different player never starts another stream.
use super::{Action, App, LibTab, NpTab, Page, Repeat, nowplaying, shell, widgets as w};
use crate::{
    model::Track,
    theme::{self, icon},
};
use egui::{
    Align2 as A, Color32 as C, Context, Pos2, Rect, Response, Sense, Stroke, StrokeKind, Ui, pos2,
    vec2,
};
use std::time::Duration;

#[derive(Default)]
pub(super) struct State {
    pub extended: bool,
    edit: bool,
    request_autoplay: bool,
    last_track: String,
    bins: Vec<f32>,
    full: Option<Vec<f32>>,
    analyzed: Option<u64>,
    worker: Option<std::thread::JoinHandle<(u64, Option<Vec<f32>>)>>,
    retry: f64,
    pub(super) narrow_playlist: bool,
}

#[derive(Clone, Copy)]
struct Ink {
    day: bool,
    fg: C,
    sub: C,
    ice: C,
    tone: C,
}
fn alpha(c: C, a: f32) -> C {
    theme::with_alpha(c, a.clamp(0., 1.))
}
fn mix(a: C, b: C, v: f32) -> C {
    theme::lerp_color(a, b, v)
}
fn box_at(x: f32, y: f32, w: f32, h: f32) -> Rect {
    Rect::from_min_size(pos2(x, y), vec2(w, h))
}
fn centered(p: Pos2, w: f32, h: f32) -> Rect {
    Rect::from_center_size(p, vec2(w, h))
}
fn label(ui: &Ui, at: Pos2, s: &str, size: f32, c: C, bold: bool, width: f32) {
    let f = if bold {
        theme::bold(size)
    } else {
        theme::regular(size)
    };
    let g = w::galley(ui, s, f, c, width.max(1.));
    let pos = at - g.size() * 0.5;
    w::galley_tipped(ui, pos, g, c, s);
}
fn hit(ui: &Ui, r: Rect, id: impl std::hash::Hash + std::fmt::Debug, name: &str) -> Response {
    let resp = ui
        .interact(r, ui.scope_id().with(id), Sense::click())
        .on_hover_cursor(egui::CursorIcon::PointingHand);
    resp.widget_info(|| egui::WidgetInfo::labeled(egui::Role::Button, true, name));
    resp
}
fn glyph(ui: &Ui, p: Pos2, ic: char, size: f32, name: &str, color: C) -> Response {
    let resp = hit(ui, centered(p, 34., 34.), (ic as u32, p.x as i32), name);
    if resp.hovered() {
        ui.painter().circle_filled(p, 16., alpha(color, 0.10));
    }
    w::icon_at(ui, p, ic, size, color);
    resp.on_hover_text(name)
}
fn dots(ui: &Ui, p: Pos2, id: &str, c: C) -> Response {
    let resp = hit(ui, centered(p, 33., 32.), id, tr!("coda-more"));
    if resp.hovered() {
        ui.painter().circle_filled(p, 16., alpha(c, 0.12));
    }
    for dx in [-6., 0., 6.] {
        ui.painter().circle_filled(p + vec2(dx, 0.), 1.45, c);
    }
    resp
}
fn glow(ui: &Ui, at: Pos2, r: f32, c: C, strength: f32) {
    let mut m = egui::Mesh::default();
    m.colored_vertex(at, alpha(c, strength));
    for j in 0..=40 {
        let t = std::f32::consts::TAU * j as f32 / 40.;
        m.colored_vertex(at + vec2(t.cos(), t.sin()) * r, C::TRANSPARENT);
        if j > 0 {
            m.add_triangle(0, j, j + 1);
        }
    }
    ui.painter().add(m);
}
fn glass(ui: &Ui, r: Rect, ink: Ink, rad: f32, side: bool) {
    let p = ui.painter();
    w::soft_shadow(ui, r, rad, 26., if ink.day { 0.07 } else { 0.15 });
    let fill = if ink.day {
        alpha(C::WHITE, if side { 0.39 } else { 0.54 })
    } else if side {
        alpha(C::from_rgb(23, 49, 89), 0.36)
    } else {
        alpha(mix(ink.tone, C::WHITE, 0.25), 0.24)
    };
    p.rect_filled(r, rad, fill);
    p.rect_stroke(
        r,
        rad,
        Stroke::new(1., alpha(C::WHITE, if ink.day { 0.83 } else { 0.19 })),
        StrokeKind::Inside,
    );
    p.line_segment(
        [r.left_top() + vec2(rad, 1.), r.right_top() + vec2(-rad, 1.)],
        Stroke::new(1., alpha(C::WHITE, if ink.day { 0.57 } else { 0.14 })),
    );
}
pub(super) fn browse(ui: &Ui, r: Rect) {
    let day = theme::light();
    backdrop(
        ui,
        r,
        Ink {
            day,
            fg: C::WHITE,
            sub: C::WHITE,
            ice: C::WHITE,
            tone: C::from_rgb(66, 124, 218),
        },
    );
    ui.painter().rect_filled(
        r,
        0.,
        if day {
            alpha(C::WHITE, 0.34)
        } else {
            alpha(C::from_rgb(4, 14, 31), 0.45)
        },
    );
}
fn backdrop(ui: &Ui, r: Rect, ink: Ink) {
    // One small color mesh, independent of the size of the window. The hue
    // follows the real cover's cross-faded accent, including monochrome art.
    let mut m = egui::Mesh::default();
    const W: u32 = 42;
    const H: u32 = 26;
    for j in 0..=H {
        for i in 0..=W {
            let x = i as f32 / W as f32;
            let y = j as f32 / H as f32;
            let pool = |a: f32, b: f32, c: f32, d: f32| {
                (-((x - a) / c).powi(2) - ((y - b) / d).powi(2)).exp()
            };
            let v = pool(0.42, 0.47, 0.29, 0.31) * 0.69
                + pool(0.17, 0.7, 0.3, 0.19) * 0.35
                + pool(0.85, 0.26, 0.16, 0.23) * 0.36
                + pool(0.44, 0.88, 0.16, 0.14) * 0.35;
            let col = if ink.day {
                mix(
                    C::from_rgb(239, 245, 250),
                    mix(ink.tone, C::WHITE, 0.23),
                    (v * 0.68 + 0.2 * (1. - y)).min(0.8),
                )
            } else {
                let base = mix(C::from_rgb(6, 12, 22), ink.tone, (1. - y) * 0.14);
                let blue = pool(0.19, 0.46, 0.30, 0.42) * 0.45
                    + pool(0.66, 0.34, 0.34, 0.31) * 0.42
                    + pool(0.39, 0.88, 0.33, 0.13) * 0.31;
                mix(
                    mix(base, ink.tone, blue),
                    C::from_rgb(184, 203, 234),
                    pool(0.43, 0.46, 0.19, 0.25) * 0.5,
                )
            };
            m.colored_vertex(r.min + vec2(x * r.width(), y * r.height()), col);
            if i > 0 && j > 0 {
                let n = j * (W + 1) + i;
                m.add_triangle(n - W - 2, n - W - 1, n);
                m.add_triangle(n - W - 2, n, n - 1);
            }
        }
    }
    ui.painter().add(m);
}
pub(super) fn credit(ctx: &Context, r: Rect, day: bool, custom: bool) {
    let at = if custom {
        r.right_bottom() - vec2(24., 16.)
    } else {
        r.right_bottom() - vec2(14., 7.)
    };
    ctx.layer_painter(egui::LayerId::new(
        egui::Order::Foreground,
        egui::Id::unique("coda-credit"),
    ))
    .text(
        at,
        A::RIGHT_CENTER,
        "Powered By Kixha's R.Q.H",
        theme::regular(if custom { 11. } else { 9. }),
        alpha(if day { C::BLACK } else { C::WHITE }, 0.65),
    );
}
pub(super) fn return_button(app: &mut App, ui: &mut Ui, r: Rect) {
    let pos = pos2(r.left() + 14., r.bottom() - 43.);
    egui::Area::new(egui::Id::unique("coda-return"))
        .order(egui::Order::Foreground)
        .fixed_pos(pos)
        .show(ui.ctx(), |u| {
            if u.button(tr!("coda-main")).clicked() {
                app.coda.extended = false;
                app.np_tab = NpTab::UpNext;
            }
        });
}
fn header(app: &mut App, ui: &mut Ui, r: Rect, ink: Ink) {
    super::titlebar::drag_area_over_search(ui, r, "coda-drag");
    let wide = r.width() >= 1090.;
    let y = r.center().y;
    let x = r.left() + if wide { 34. } else { 17. };
    let mark = box_at(x, y - 12., 94., 24.);
    egui::Image::new(egui::include_image!("../../assets/icon/coda.png"))
        .tint(ink.fg)
        .paint_at(ui, mark);
    if hit(ui, mark, "coda-home", tr!("coda-home")).clicked() {
        app.go(Page::Home);
    }
    let mut nav = x + if wide { 142. } else { 114. };
    if glyph(
        ui,
        pos2(nav, y),
        icon::CHEVRON_LEFT,
        18.,
        tr!("coda-home"),
        ink.fg,
    )
    .clicked()
    {
        app.nav_back(ui.ctx());
    }
    if wide {
        if glyph(
            ui,
            pos2(nav + 36., y),
            icon::CHEVRON_RIGHT,
            18.,
            tr!("ui-next"),
            ink.sub,
        )
        .clicked()
            && !app.forward.is_empty()
        {
            app.np_open = false;
            app.nav_forward();
        }
        nav += 49.;
    }
    nav += 26.;
    let tiny = r.width() < 754.;
    for (name, page) in [
        (tr!("coda-home"), Some(Page::Home)),
        (tr!("coda-explore"), Some(Page::Explore)),
        (tr!("coda-library"), Some(Page::Library(LibTab::Playlists))),
        (tr!("coda-playing"), None),
    ] {
        if tiny || page.is_none() && !wide {
            continue;
        }
        let font = theme::semibold(if wide { 15. } else { 14. });
        let rect = ui.painter().text(
            pos2(nav, y),
            A::LEFT_CENTER,
            name,
            font,
            if page.is_some() { ink.sub } else { ink.fg },
        );
        if let Some(page) = page {
            let h = hit(ui, rect.expand2(vec2(6., 9.)), name, name);
            if h.hovered() {
                ui.painter().hline(
                    rect.x_range(),
                    rect.bottom() + 3.,
                    Stroke::new(1.5, ink.ice),
                );
            }
            if h.clicked() {
                app.go(page);
            }
        }
        nav = rect.right() + if wide { 33. } else { 19. };
    }
    let right = super::titlebar::buttons_rect(ui.ctx()).map_or(r.right() - 14., |v| v.left() - 44.);
    if wide && super::titlebar::buttons_rect(ui.ctx()).is_some() {
        ui.painter().vline(
            right + 22.,
            (y - 8.)..=(y + 8.),
            Stroke::new(1., alpha(ink.sub, 0.25)),
        );
    }
    if glyph(
        ui,
        pos2(right - 18., y),
        icon::SETTINGS,
        21.,
        tr!("settings-title"),
        ink.fg,
    )
    .clicked()
    {
        app.go(Page::Settings);
    }
    let p = pos2(right - 67., y);
    let mode =
        hit(ui, centered(p, 34., 34.), "mode", tr!("coda-skin")).on_hover_text(tr!("coda-skin"));
    if mode.hovered() {
        ui.painter().circle_filled(p, 16., alpha(ink.fg, 0.1));
    }
    let paint = ui.painter();
    if ink.day {
        super::vector::lucide(
            ui,
            "M20.98 13.02A9 9 0 0 1 10.98 3.02a9 9 0 1 0 10 10Z",
            p,
            19.,
            ink.fg,
        );
    } else {
        paint.circle_stroke(p, 4.3, Stroke::new(1.5, ink.fg));
        for k in 0..8 {
            let t = k as f32 * std::f32::consts::FRAC_PI_4;
            let d = vec2(t.cos(), t.sin());
            paint.line_segment([p + d * 7., p + d * 9.5], Stroke::new(1.4, ink.fg));
        }
    }
    if mode.clicked() {
        app.appearance = if ink.day {
            theme::Appearance::Dark
        } else {
            theme::Appearance::Light
        };
    }
    let search = pos2(right - if wide { 202. } else { 111. }, y);
    let sr = box_at(search.x - 15., y - 17., if wide { 106. } else { 30. }, 34.);
    w::icon_at(ui, search, icon::SEARCH, 19., ink.fg);
    if wide {
        paint.text(
            search + vec2(18., 0.),
            A::LEFT_CENTER,
            tr!("coda-search"),
            theme::regular(15.),
            ink.sub,
        );
    }
    if wide {
        let key = centered(search + vec2(77., 0.), 44., 20.);
        paint.rect_stroke(
            key,
            4.,
            Stroke::new(1., alpha(ink.sub, 0.26)),
            StrokeKind::Inside,
        );
        paint.text(
            key.center(),
            A::CENTER_CENTER,
            "Ctrl K",
            theme::regular(12.),
            ink.sub,
        );
    }
    if hit(ui, sr, "search", tr!("coda-search")).clicked() {
        app.np_open = false;
        app.search_refocus = true;
    }
}

/// RMS by time, normalized against a high percentile to retain quiet passages.
fn measure(samples: impl Iterator<Item = f32>, count: usize) -> Option<Vec<f32>> {
    const N: usize = 512;
    if count < N {
        return None;
    }
    let mut values = vec![0f32; N];
    let mut read = 0;
    for (i, v) in samples.take(count).enumerate() {
        values[i * N / count] += v * v;
        read += 1;
        if i % 262144 == 0 {
            std::thread::yield_now();
        }
    }
    if read < count * 9 / 10 {
        return None;
    }
    let mut sorted = values.clone();
    sorted.sort_by(f32::total_cmp);
    let peak = sorted[N * 97 / 100].max(0.00001);
    for v in &mut values {
        *v = (*v / peak).sqrt().clamp(0., 1.);
    }
    Some(values)
}
fn refresh_wave(app: &mut App, ui: &Ui, total: f32) {
    let generation = app.generation;
    let state = &mut app.coda;
    if state.worker.as_ref().is_some_and(|job| job.is_finished()) {
        if let Some(job) = state.worker.take()
            && let Ok((id, values)) = job.join()
            && id == generation
        {
            state.full = values;
        }
    }
    if state.worker.is_some()
        || state.full.is_some()
        || state.analyzed == Some(generation)
        || !(1.0..=900.).contains(&total)
    {
        return;
    }
    let now = ui.input(|i| i.time);
    if now < state.retry {
        return;
    }
    state.retry = now + 0.75;
    if let Some(source) = app.audio.status.waveform_source(generation) {
        state.analyzed = Some(generation);
        let ctx = ui.ctx().clone();
        state.worker = std::thread::Builder::new()
            .name("coda-wave".into())
            .spawn(move || {
                use rodio::Source;
                let wave = crate::stream::decoder_in_memory(source).ok().and_then(|d| {
                    let count = (d.sample_rate().get() as f64
                        * d.channels().get() as f64
                        * total as f64) as usize;
                    measure(d, count)
                });
                ctx.request_repaint();
                (generation, wave)
            })
            .ok();
    }
}
#[test]
fn wave_keeps_silence_and_rejects_incomplete_streams() {
    let bins = measure((0..4096).map(|i| if i < 2048 { 0. } else { 0.4 }), 4096).unwrap();
    assert!(bins[..256].iter().all(|v| *v == 0.));
    assert!(bins[256..].iter().all(|v| *v > 0.99));
    assert!(measure(std::iter::repeat_n(0.2, 80), 4096).is_none());
}
fn player(app: &mut App, ui: &mut Ui, r: Rect, t: &Track, ink: Ink) {
    let scale = (r.height() / 734.).clamp(0.48, 1.28).min(r.width() / 840.);
    let center = r.center().x;
    let side = (332. * scale).min(r.width() * 0.38);
    let pos = pos2(center, r.top() + r.height() * 0.28);
    let now = app.queue.index.unwrap_or(0);
    let n = app.queue.entries.len();
    let suggestions = if n <= now + 2 {
        app.related.suggested(&app.queue)
    } else {
        Vec::new()
    };
    for dir in [-1isize, 1] {
        let mut next = now.checked_add_signed(dir).filter(|&x| x < n);
        if next.is_none() && n > 1 && (n > 2 || app.queue.repeat == Repeat::All) {
            next = Some(if dir < 0 { n - 1 } else { 0 });
            if dir < 0 && n > 3 {
                let right = app.queue.entries[1].track.thumbs.first().map(|t| &t.url);
                if let Some(idx) = (2..n).rev().take(12).find(|&idx| {
                    app.queue.entries[idx].track.thumbs.first().map(|t| &t.url) != right
                }) {
                    next = Some(idx);
                }
            }
        }
        let Some(track) = next
            .map(|i| &app.queue.entries[i].track)
            .or_else(|| suggestions.get(usize::from(dir < 0 && n == 1)).copied())
        else {
            continue;
        };
        let w = side * 0.713;
        let cr = centered(pos + vec2(dir as f32 * side * 0.93, 0.), w, w);
        let s = hit(ui, cr, ("coda-side", dir), &track.title);
        let mut sub = ui.new_child(egui::UiBuilder::new().max_rect(cr));
        sub.set_opacity(if s.hovered() {
            1.
        } else if ink.day {
            0.87
        } else {
            0.74
        });
        let art = cr.expand(if s.hovered() { 3. } else { 0. });
        if track.thumbs.is_empty() {
            w::paint_song_cover(&sub, art, track, 6.);
        } else {
            w::paint_preview_cover(
                &sub,
                art,
                &track.thumbs,
                w,
                6.,
                vec2(dir as f32 * 0.135, 0.),
            );
        }
        if s.clicked() {
            app.actions
                .push(next.map_or_else(|| Action::Radio(track.clone()), Action::QueueJump));
        }
        s.on_hover_text(format!("{} · {}", track.title, track.artist_line()));
    }
    let cover = centered(pos, side, side);
    w::soft_shadow(ui, cover, 7., 30., if ink.day { 0.21 } else { 0.38 });
    w::paint_song_cover(ui, cover, t, 7.);
    ui.painter().rect_stroke(
        cover,
        7.,
        Stroke::new(1., alpha(C::WHITE, 0.16)),
        StrokeKind::Inside,
    );
    let cover_click = hit(
        ui,
        cover,
        "coda-cover",
        if app.playing() {
            tr!("ui-pause")
        } else {
            tr!("ui-play")
        },
    );
    if cover_click.clicked() {
        app.actions.push(Action::TogglePlay);
    }
    let liked = app.liked.contains(&t.id);
    w::right_click_menu(&cover_click).show(|ui| shell::bar_song_menu(app, ui, t, liked, None));
    let bar_h = (158. * scale).clamp(95., 190.);
    let pad = (r.width() * 0.073).min(108.);
    let bar = box_at(
        r.left() + pad,
        r.bottom() - r.height() * 0.09 - bar_h,
        r.width() - 2. * pad,
        bar_h,
    );
    let mid = (cover.bottom() + bar.top()) * 0.5;
    label(
        ui,
        pos2(center, mid - 15. * scale),
        &t.title,
        (36. * scale).clamp(20., 44.),
        ink.fg,
        true,
        r.width() - 38.,
    );
    let mut by = t.artist_line();
    if let Some(a) = &t.album
        && !a.name.is_empty()
    {
        if !by.is_empty() {
            by.push_str("  ·  ");
        }
        by.push_str(&a.name);
    }
    label(
        ui,
        pos2(center, mid + 22. * scale),
        &by,
        (17. * scale).clamp(13., 22.),
        ink.sub,
        false,
        r.width() - 40.,
    );
    glass(ui, bar, ink, bar_h * 0.17, false);
    controls(app, ui, bar, t, ink, liked);
}
fn controls(app: &mut App, ui: &mut Ui, r: Rect, t: &Track, ink: Ink, liked: bool) {
    let s = (r.height() / 158.).clamp(0.60, 1.20);
    let l = r.left() + 32. * s;
    let end = r.right() - 32. * s;
    let wave = box_at(l, r.top() + 16. * s, end - l, 47. * s);
    let (pos, total) = nowplaying::song_times(app, t);
    let frac = if total > 0. {
        (pos / total).clamp(0., 1.)
    } else {
        0.
    };
    let mut mark = frac;
    if total > 0. {
        let hit = ui
            .interact(
                wave,
                ui.scope_id().with("coda-seek"),
                Sense::click_and_drag(),
            )
            .on_hover_cursor(egui::CursorIcon::PointingHand);
        if let Some(p) = hit.interact_pointer_pos() {
            mark = ((p.x - l) / wave.width()).clamp(0., 1.);
            if hit.dragged() {
                app.seek_drag = Some(mark * total);
            }
        }
        if hit.drag_stopped() || hit.clicked() {
            app.seek_drag = None;
            app.seek_to(Duration::from_secs_f32(mark * total));
        }
        if let Some(p) = hit.hover_pos() {
            hit.on_hover_text(super::fmt_time(
                (((p.x - l) / wave.width()).clamp(0., 1.) * total) as u32,
            ));
        }
    }
    let paint = ui.painter();
    let bars = (wave.width() / 3.1).round().clamp(96., 440.) as usize;
    let spectrum = app.audio.status.spectrum();
    if app.coda.last_track != t.id {
        app.coda.last_track.clone_from(&t.id);
        app.coda.full = None;
        app.coda.retry = 0.;
        app.coda.bins = vec![0.; 512];
    }
    refresh_wave(app, ui, total);
    if app.coda.bins.is_empty() {
        app.coda.bins = vec![0.; 512];
    }
    if app.playing() && !app.buffering {
        let i = (frac * 511.) as usize;
        app.coda.bins[i] = app.coda.bins[i].max(app.audio.status.level().sqrt());
    }
    for i in 0..bars {
        let x = (i as f32 + 0.5) / bars as f32;
        let ux = x * (spectrum.len() - 1) as f32;
        let j = ux.floor() as usize;
        let level = egui::lerp(
            spectrum[j]..=spectrum[(j + 1).min(spectrum.len() - 1)],
            ux.fract(),
        );
        // Played sections use measured levels. Before that, show the live analyzer.
        let peak = app.coda.bins[(x * 511.) as usize];
        let power = if let Some(bins) = &app.coda.full {
            bins[(x * 511.) as usize] * 0.85
        } else if peak > 0. {
            peak
        } else {
            // A live frequency display while a complete waveform is not available.
            let band = spectrum[(i * 7 + i / 9) % spectrum.len()];
            ((level * 0.52 + band * 0.48).max(0.) * 2.8)
                .sqrt()
                .min(0.93)
        };
        let h = (1.8 + power.clamp(0., 1.) * (wave.height() * 0.46)).min(wave.height() * 0.5);
        let c = if x <= mark {
            ink.fg
        } else {
            alpha(ink.fg, 0.32)
        };
        paint.rect_filled(
            centered(pos2(l + wave.width() * x, wave.center().y), 1.9, h * 2.),
            1.,
            c,
        );
    }
    let head = wave.left() + mark * wave.width();
    for (spread, opacity) in [(14., 0.05), (9., 0.09), (5., 0.14)] {
        paint.vline(
            head,
            wave.y_range(),
            Stroke::new(spread, alpha(ink.ice, opacity)),
        );
    }
    paint.vline(head, wave.y_range(), Stroke::new(2.2, ink.fg));
    let stamp = wave.bottom() + 9. * s;
    paint.text(
        pos2(l, stamp),
        A::LEFT_CENTER,
        super::fmt_time((mark * total) as u32),
        theme::regular(12.5),
        ink.sub,
    );
    paint.text(
        pos2(end, stamp),
        A::RIGHT_CENTER,
        super::fmt_end(pos, total, app.time_left),
        theme::regular(12.5),
        ink.sub,
    );
    let y = r.bottom() - 43. * s;
    let center = r.center().x;
    let compact = r.width() < 575.;
    let gap = (r.width() / 12.8).clamp(42., 78.);
    let at = |n: f32| {
        pos2(
            center
                + if n.abs() > 1. {
                    n * gap * 0.88
                } else {
                    n * gap
                },
            y,
        )
    };
    let repeat = app.queue.repeat;
    if glyph(
        ui,
        at(-2.),
        icon::SHUFFLE,
        19.,
        tr!("ui-shuffle"),
        if app.queue.shuffled() {
            ink.ice
        } else {
            ink.sub
        },
    )
    .clicked()
    {
        app.toggle_shuffle();
    }
    for dir in [-1., 1.] {
        let pos = at(dir);
        let name = if dir < 0. {
            tr!("ui-previous")
        } else {
            tr!("ui-next")
        };
        let skip =
            hit(ui, centered(pos, 34., 34.), ("coda-skip", dir as i32), name).on_hover_text(name);
        if skip.hovered() {
            paint.circle_filled(pos, 16., alpha(ink.fg, 0.12));
        }
        let k = s.clamp(0.82, 1.12);
        paint.add(egui::Shape::convex_polygon(
            vec![
                pos + vec2(-6.8 * dir, -9.) * k,
                pos + vec2(6.2 * dir, 0.) * k,
                pos + vec2(-6.8 * dir, 9.) * k,
            ],
            ink.fg,
            Stroke::NONE,
        ));
        paint.rect_filled(
            centered(pos + vec2(6.7 * dir * k, 0.), 1.6 * k, 18. * k),
            1.,
            ink.fg,
        );
        if skip.clicked() {
            if dir < 0. {
                app.prev();
            } else {
                app.next();
            }
        }
    }
    if glyph(
        ui,
        at(2.),
        if repeat == Repeat::One {
            icon::REPEAT_1
        } else {
            icon::REPEAT
        },
        19.,
        tr!("ui-repeat"),
        if repeat == Repeat::Off {
            ink.sub
        } else {
            ink.ice
        },
    )
    .clicked()
    {
        app.queue.repeat = repeat.next();
    }
    for (on, n) in [(repeat != Repeat::Off, 2.), (app.queue.shuffled(), -2.)] {
        if on {
            paint.circle_filled(at(n) + vec2(0., 15.), 2., ink.ice);
        }
    }
    let (ic, tip) = if app.playing() {
        (icon::PAUSE, tr!("ui-pause"))
    } else {
        (icon::PLAY, tr!("ui-play"))
    };
    let play = hit(ui, centered(at(0.), 55. * s, 55. * s), "coda-play", tip).on_hover_text(tip);
    glow(
        ui,
        at(0.),
        63. * s,
        ink.ice,
        if play.hovered() { 0.63 } else { 0.38 },
    );
    let rad = 27. * s + if play.hovered() { 1. } else { 0. };
    paint.circle_filled(at(0.), rad, ink.fg);
    let inv = if ink.day {
        C::WHITE
    } else {
        C::from_rgb(13, 28, 53)
    };
    if ic == icon::PAUSE {
        for sign in [-1., 1.] {
            paint.rect_filled(
                centered(at(0.) + vec2(sign * 6. * s, 0.), 7. * s, 20. * s),
                1.6,
                inv,
            );
        }
    } else {
        w::icon_at(ui, at(0.), ic, 26. * s, inv);
    }
    if app.buffering {
        egui::Spinner::new()
            .color(ink.ice)
            .paint_at(ui, centered(at(0.), 61. * s, 61. * s));
    }
    if play.clicked() {
        app.actions.push(Action::TogglePlay);
    }
    let heart = pos2(l + 10., y);
    if !compact {
        super::vector::heart(ui, heart, 22., liked, if liked { ink.ice } else { ink.fg });
        if hit(ui, centered(heart, 34., 34.), "coda-like", tr!("ui-like")).clicked() {
            app.actions.push(Action::Like(t.clone(), !liked));
        }
    }
    if !compact
        && glyph(
            ui,
            heart + vec2(86., 0.),
            icon::LIST_PLUS,
            20.,
            tr!("ui-add-playlist"),
            ink.fg,
        )
        .clicked()
    {
        app.actions.push(Action::AddToPlaylist(vec![t.clone()]));
    }
    let more = dots(
        ui,
        heart + vec2(if compact { 0. } else { 44. }, 0.),
        "coda-song-more",
        ink.fg,
    );
    w::menu_popup(&more).show(|ui| {
        if ui.button(tr!("coda-classic")).clicked() {
            app.coda.extended = true;
            ui.close();
        }
        if ui.button(tr!("coda-full")).clicked() {
            app.toggle_fullscreen(ui.ctx());
            ui.close();
        }
        w::menu_divider(ui);
        shell::bar_song_menu(app, ui, t, liked, None);
    });
    let speaker = pos2(end - if compact { 10. } else { 98. }, y);
    if glyph(
        ui,
        speaker,
        if app.audio.volume() > 0. {
            icon::VOLUME_2
        } else {
            icon::VOLUME_X
        },
        20.,
        tr!("ui-volume"),
        ink.fg,
    )
    .clicked()
    {
        super::mini::toggle_mute(app, ui);
    }
    if !compact {
        shell::volume_slider(app, ui, box_at(end - 75., y - 11., 75., 22.), "coda-volume");
    }
}

fn drawer(app: &mut App, ui: &mut Ui, r: Rect, ink: Ink, now: f64) {
    let ink = if ink.day && app.np_tab == NpTab::Lyrics {
        ui.painter().rect_filled(r, 23., C::from_rgb(24, 45, 68));
        Ink {
            day: false,
            fg: C::WHITE,
            sub: C::from_rgb(212, 228, 246),
            ..ink
        }
    } else {
        ink
    };
    glass(ui, r, ink, 23., true);
    let rect = r.shrink2(vec2(17., 12.));
    let y = rect.top() + 18.;
    let mut x = rect.left() + 6.;
    for (tab, name) in [
        (NpTab::UpNext, tr!("coda-queue")),
        (NpTab::Lyrics, tr!("coda-lyrics")),
    ] {
        let on = app.np_tab == tab || (tab == NpTab::UpNext && app.np_tab == NpTab::Art);
        let b = ui.painter().text(
            pos2(x, y),
            A::LEFT_CENTER,
            name,
            theme::semibold(16.),
            if on { ink.fg } else { ink.sub },
        );
        if on {
            ui.painter()
                .hline(b.x_range(), y + 27., Stroke::new(2., ink.fg));
        }
        if hit(ui, b.expand(7.), ("tab", name), name).clicked() {
            app.np_tab = tab;
            app.coda.edit = false;
        }
        x = b.right() + 26.;
    }
    let more = dots(ui, pos2(rect.right() - 14., y), "queue-more", ink.sub);
    w::menu_popup(&more).show(|ui| {
        if ui.button(tr!("device-queue")).clicked() {
            app.actions.push(Action::NewDevice(
                app.queue.entries.iter().map(|e| e.track.clone()).collect(),
            ));
            ui.close();
        }
        if ui.button(tr!("coda-tools")).clicked() {
            app.np_tab = NpTab::UpNext;
            app.coda.edit = true;
            ui.close();
        }
        if ui.button(tr!("player-related")).clicked() {
            app.np_tab = NpTab::Related;
            ui.close();
        }
        if app.show_comments && ui.button(tr!("player-comments")).clicked() {
            app.np_tab = NpTab::Comments;
            ui.close();
        }
        if ui.button(tr!("coda-classic")).clicked() {
            app.coda.extended = true;
            ui.close();
        }
    });
    ui.painter().hline(
        rect.x_range(),
        y + 28.,
        Stroke::new(1., alpha(ink.fg, 0.16)),
    );
    let body = rect.with_min_y(y + 37.);
    let mut sub = ui.new_child(egui::UiBuilder::new().max_rect(body).id_salt("coda-list"));
    sub.set_clip_rect(body.intersect(ui.clip_rect()));
    match app.np_tab {
        NpTab::Lyrics => {
            let before = theme::set_mode(ui.ctx(), false);
            nowplaying::lyrics_panel(app, &mut sub, body, now, false);
            theme::set_mode(ui.ctx(), before);
        }
        NpTab::Related => super::related::panel(app, &mut sub, now),
        NpTab::Comments => super::comments::panel(app, &mut sub),
        _ if app.coda.edit => shell::queue_list(app, &mut sub, "coda-edit"),
        _ => {
            let playing = app.playing();
            let i0 = app.queue.index.unwrap_or(0);
            let len = app.queue.entries.len();
            let queued = len.saturating_sub(i0);
            let suggestions = if queued <= 5 {
                app.related.suggested(&app.queue)
            } else {
                Vec::new()
            };
            let rows = queued + suggestions.len();
            let split_after = queued.min(5);
            let recommend = !suggestions.is_empty()
                || app
                    .queue
                    .entries
                    .get(i0 + 5)
                    .is_some_and(|e| app.queue.radio_ids.contains(&e.track.id));
            let key = egui::Id::unique(("coda-upcoming", i0));
            let item_h = (body.height() / 10.).clamp(52., 66.);
            sub.spacing_mut().item_spacing.y = 0.;
            egui::ScrollArea::vertical()
                .id_salt(key)
                .auto_shrink([false, false])
                .show_rows(&mut sub, item_h, rows + 1, |ui, range| {
                    for j in range {
                        let (r, _) = ui.allocate_exact_size(
                            vec2(ui.available_width(), item_h),
                            Sense::hover(),
                        );
                        let y = r.center().y;
                        if j == split_after {
                            ui.painter().hline(
                                r.shrink(6.).x_range(),
                                r.top() + 5.,
                                Stroke::new(1., alpha(ink.fg, 0.14)),
                            );
                            if j < rows {
                                ui.painter().text(
                                    pos2(r.left() + 8., y),
                                    A::LEFT_CENTER,
                                    if recommend {
                                        tr!("coda-recommend")
                                    } else {
                                        tr!("coda-backlog")
                                    },
                                    theme::semibold(14.),
                                    ink.fg,
                                );
                            }
                            let sr = box_at(r.right() - 38., y - 8., 29., 16.);
                            let on = app.autoplay;
                            ui.painter().text(
                                pos2(sr.left() - 10., y),
                                A::RIGHT_CENTER,
                                tr!("coda-auto"),
                                theme::regular(13.),
                                ink.sub,
                            );
                            ui.painter().rect_filled(
                                sr,
                                8.,
                                if on { ink.ice } else { alpha(ink.fg, 0.26) },
                            );
                            ui.painter().circle_filled(
                                pos2(if on { sr.right() - 8. } else { sr.left() + 8. }, y),
                                5.5,
                                if on && !ink.day {
                                    C::from_rgb(14, 25, 42)
                                } else {
                                    C::WHITE
                                },
                            );
                            if hit(ui, sr.expand(6.), "coda-auto", tr!("coda-auto")).clicked() {
                                app.autoplay = !on;
                                if !on {
                                    app.coda.request_autoplay = true;
                                }
                            }
                            continue;
                        }
                        let i = i0 + j - usize::from(j > split_after);
                        let Some(t) = app
                            .queue
                            .entries
                            .get(i)
                            .map(|e| &e.track)
                            .or_else(|| suggestions.get(i.saturating_sub(len)).copied())
                        else {
                            continue;
                        };

                        let active = i == i0;
                        let action = hit(ui, r, ("q-song", i), &t.title);
                        if active || action.hovered() {
                            ui.painter().rect_filled(
                                r.shrink2(vec2(0., 1.)),
                                9.,
                                alpha(
                                    C::WHITE,
                                    if ink.day {
                                        0.57
                                    } else if active {
                                        0.115
                                    } else {
                                        0.058
                                    },
                                ),
                            );
                        }
                        let art = centered(pos2(r.left() + 29., y), 42., 42.);
                        w::paint_song_cover(ui, art, t, 4.);
                        let pos = pos2(art.right() + 12., y);
                        let width = r.right() - pos.x - 75.;
                        w::text_at_elided(
                            ui,
                            pos - vec2(0., 19.),
                            &t.title,
                            theme::semibold(15.5),
                            if active { ink.ice } else { ink.fg },
                            width,
                        );
                        w::text_at_elided(
                            ui,
                            pos + vec2(0., 2.),
                            &t.artist_line(),
                            theme::regular(13.5),
                            ink.sub,
                            width,
                        );
                        let end = r.right() - 29.;
                        if active {
                            for b in 0..5 {
                                let height = if playing {
                                    10. + (now as f32 * 7. + b as f32 * 2.5).sin() * 5.
                                } else {
                                    5.
                                };
                                ui.painter().rect_filled(
                                    centered(pos2(end - 4. * b as f32, y), 2., height),
                                    1.,
                                    ink.ice,
                                );
                            }
                        } else if let Some(d) = t.duration {
                            ui.painter().text(
                                pos2(end, y),
                                A::RIGHT_CENTER,
                                super::fmt_time(d),
                                theme::regular(13.),
                                ink.sub,
                            );
                        }
                        let anchor = pos2(r.right() - 11., y);
                        for dx in [-2., 2.] {
                            for dy in [-4., 0., 4.] {
                                ui.painter().circle_filled(
                                    anchor + vec2(dx, dy),
                                    0.95,
                                    alpha(ink.sub, 0.74),
                                );
                            }
                        }
                        if action.clicked() {
                            app.actions.push(if active {
                                Action::TogglePlay
                            } else {
                                if i < len {
                                    Action::QueueJump(i)
                                } else {
                                    Action::Radio(t.clone())
                                }
                            });
                        }
                        let menu = hit(
                            ui,
                            centered(anchor, 22., 34.),
                            ("row-cmd", i),
                            tr!("coda-more"),
                        );
                        let liked = app.liked.contains(&t.id);
                        w::menu_popup(&menu).show(|u| {
                            w::song_menu(
                                u,
                                t,
                                None,
                                liked,
                                None,
                                (i < len).then_some(i),
                                &mut app.actions,
                            )
                        });
                        w::right_click_menu(&action).show(|u| {
                            w::song_menu(
                                u,
                                t,
                                None,
                                liked,
                                None,
                                (i < len).then_some(i),
                                &mut app.actions,
                            )
                        });
                    }
                });
        }
    }
}
pub(super) fn show(app: &mut App, ctx: &Context, now: f64, progress: f32, day: bool) {
    let Some(t) = app.current().cloned() else {
        return;
    };
    if app
        .queue
        .entries
        .len()
        .saturating_sub(app.queue.index.unwrap_or(0))
        <= 5
    {
        super::related::ensure(app);
    }
    if std::mem::take(&mut app.coda.request_autoplay) {
        super::related::fill_missing_radio(app);
        app.top_up();
    }
    let full = ctx.content_rect();
    let sheet = full.translate(vec2(0., (1. - progress) * full.height()));
    let tone = mix(C::from_rgb(66, 124, 218), app.cover_accent(), 0.11);
    let ink = Ink {
        day,
        fg: if day {
            C::from_rgb(17, 34, 55)
        } else {
            C::from_rgb(248, 251, 255)
        },
        sub: if day {
            C::from_rgb(54, 77, 103)
        } else {
            C::from_rgb(206, 220, 237)
        },
        ice: if day {
            C::from_rgb(23, 75, 136)
        } else {
            C::from_rgb(193, 226, 255)
        },
        tone,
    };
    egui::Area::new(nowplaying::layer().id)
        .order(nowplaying::layer().order)
        .fixed_pos(sheet.min)
        .constrain(false)
        .interactable(progress >= 1.)
        .show(ctx, |ui| {
            ui.set_clip_rect(sheet.intersect(full));
            ui.allocate_rect(sheet, Sense::click());
            backdrop(ui, sheet, ink);
            let bar = sheet.with_max_y(sheet.top() + (sheet.height() * 0.09).clamp(54., 80.));
            header(app, ui, bar, ink);
            let split = sheet.width() >= 846.;
            let mut main = sheet.with_min_y(bar.bottom());
            if split {
                let w = (sheet.width() * 0.263).clamp(278., 510.);
                let q = box_at(
                    sheet.right() - w - 22.,
                    bar.bottom() + 3.,
                    w,
                    sheet.height() - bar.height() - 36.,
                );
                main = main.with_max_x(q.left() - 2.);
                drawer(app, ui, q, ink, now);
            } else {
                let p = pos2(sheet.center().x, sheet.bottom() - 21.);
                let text = if app.coda.narrow_playlist {
                    tr!("coda-playing")
                } else {
                    tr!("coda-queue")
                };
                label(ui, p, text, 14., ink.fg, true, 190.);
                if hit(ui, centered(p, 180., 30.), "small-tab", text).clicked() {
                    app.coda.narrow_playlist = !app.coda.narrow_playlist;
                }
            }
            if !split && app.coda.narrow_playlist {
                drawer(
                    app,
                    ui,
                    main.shrink(20.).with_max_y(sheet.bottom() - 43.),
                    ink,
                    now,
                );
            } else {
                player(app, ui, main, &t, ink);
            }
        });
}
