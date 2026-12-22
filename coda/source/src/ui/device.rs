//! Profile-local playlists. Only track metadata is stored. Never send device ids to YouTube.
use super::{
    App, Dialog, LibTab, Page,
    dialogs::{Membership, Ticks},
};
use crate::{
    backend::Collection,
    model::{Card, Target, Track},
};
use anyhow::{Result, ensure};
use rusqlite::{Connection, TransactionBehavior, params};
use std::{collections::HashSet, path::Path};

const PREFIX: &str = "coda.device.";
pub const LIKES: &str = "coda.device.1";
pub fn local(id: &str) -> bool {
    id.starts_with(PREFIX)
}
fn number(id: &str) -> Result<i64> {
    Ok(id
        .strip_prefix(PREFIX)
        .ok_or_else(|| anyhow::anyhow!("device list"))?
        .parse()?)
}

#[derive(Default)]
pub struct Device {
    pub cards: Vec<Card>,
    pub picker: bool,
    pub creating: bool,
    pub unavailable: bool,
}
struct Saved {
    key: i64,
    title: String,
    description: String,
    tracks: Vec<Track>,
}
impl Saved {
    fn id(&self) -> String {
        format!("{PREFIX}{}", self.key)
    }
    fn collection(self) -> Collection {
        let id = self.id();
        let title = if self.key == 1 {
            crate::tr!("device-liked").to_owned()
        } else {
            self.title
        };
        let thumbs = self
            .tracks
            .iter()
            .find(|t| !t.thumbs.is_empty())
            .map(|t| t.thumbs.clone())
            .unwrap_or_default();
        let set_ids = self.tracks.iter().map(|t| Some(t.id.clone())).collect();
        Collection {
            id,
            is_album: false,
            save_id: None,
            mix: None,
            title,
            subtitle: crate::tr!("device-only").to_owned(),
            artists: vec![],
            description: Some(self.description),
            thumbs,
            count: Some(self.tracks.len() as u64),
            tracks: self.tracks,
            album_credit_videos: vec![],
            set_ids,
            owned: true,
            sorts: vec![],
            suggestions_token: None,
        }
    }
}
fn connect(dir: &Path) -> Result<Connection> {
    std::fs::create_dir_all(dir)?;
    let db = Connection::open(dir.join("playlists.sqlite3"))?;
    db.busy_timeout(std::time::Duration::from_millis(1200))?;
    db.execute_batch("CREATE TABLE IF NOT EXISTS device_lists (
        id INTEGER PRIMARY KEY AUTOINCREMENT, title TEXT NOT NULL, description TEXT NOT NULL, tracks TEXT NOT NULL);
        INSERT OR IGNORE INTO device_lists(id,title,description,tracks) VALUES(1,'','','[]');")?;
    Ok(db)
}
fn read(db: &Connection, key: i64) -> Result<Saved> {
    let (title, description, raw): (String, String, String) = db.query_row(
        "SELECT title,description,tracks FROM device_lists WHERE id=?1",
        [key],
        |r| Ok((r.get(0)?, r.get(1)?, r.get(2)?)),
    )?;
    Ok(Saved {
        key,
        title,
        description,
        tracks: serde_json::from_str(&raw)?,
    })
}
fn all(db: &Connection) -> Result<Vec<Saved>> {
    let mut q = db.prepare("SELECT id FROM device_lists ORDER BY (id=1) DESC,id DESC")?;
    q.query_map([], |r| r.get(0))?
        .map(|id| read(db, id?))
        .collect()
}
fn append(to: &mut Vec<Track>, tracks: &[Track]) {
    let mut have: HashSet<_> = to.iter().map(|t| t.id.clone()).collect();
    to.extend(
        tracks
            .iter()
            .filter(|t| !t.id.is_empty() && have.insert(t.id.clone()))
            .cloned(),
    );
}
fn create(db: &Connection, title: &str, tracks: &[Track]) -> Result<i64> {
    ensure!(!title.trim().is_empty(), "empty title");
    let mut unique = vec![];
    append(&mut unique, tracks);
    db.execute(
        "INSERT INTO device_lists(title,description,tracks) VALUES(?1,'',?2)",
        params![title.trim(), serde_json::to_string(&unique)?],
    )?;
    Ok(db.last_insert_rowid())
}
fn edit(db: &Connection, key: i64, change: impl FnOnce(&mut Saved) -> Result<()>) -> Result<()> {
    let mut list = read(db, key)?;
    change(&mut list)?;
    db.execute(
        "UPDATE device_lists SET title=?1,description=?2,tracks=?3 WHERE id=?4",
        params![
            list.title,
            list.description,
            serde_json::to_string(&list.tracks)?,
            key
        ],
    )?;
    Ok(())
}
fn transaction<T>(
    dir: &Path,
    change: impl FnOnce(&Connection) -> Result<T>,
) -> Result<(T, Vec<Saved>)> {
    let mut db = connect(dir)?;
    let tx = db.transaction_with_behavior(TransactionBehavior::Immediate)?;
    let result = change(&tx)?;
    let lists = all(&tx)?;
    tx.commit()?;
    Ok((result, lists))
}
pub fn export(dir: &Path, id: &str) -> Result<Collection> {
    Ok(read(&connect(dir)?, number(id)?)?.collection())
}

impl App {
    fn device_change<T>(&mut self, change: impl FnOnce(&Connection) -> Result<T>) -> Option<T> {
        match transaction(self.backend.data_dir(), change) {
            Ok((result, lists)) => {
                self.device.unavailable = false;
                let mut opened = vec![];
                self.device.cards = lists
                    .into_iter()
                    .map(|saved| {
                        let c = saved.collection();
                        let card = Card {
                            title: c.title.clone(),
                            subtitle: format!(
                                "{} · {}",
                                crate::tr!("device-only"),
                                c.item_count(c.tracks.len() as u64)
                            ),
                            thumbs: c.thumbs.clone(),
                            target: Target::Playlist(c.id.clone()),
                            round: false,
                            links: vec![],
                            album: None,
                        };
                        opened.push(c);
                        card
                    })
                    .collect();
                self.lists.set_device(opened);
                self.sync_device_hearts();
                Some(result)
            }
            Err(e) => {
                log::error!("device playlists: {e:#}");
                self.device.unavailable = true;
                self.toast(crate::tr!("device-error"));
                None
            }
        }
    }
    pub(super) fn reload_device(&mut self) {
        self.device_change(|_| Ok(()));
    }
    pub(super) fn sync_device_hearts(&mut self) {
        if !self.logged_in {
            self.liked = self
                .lists
                .get(LIKES)
                .into_iter()
                .flat_map(|o| o.c.tracks.iter().map(|t| t.id.clone()))
                .collect();
        }
    }
    pub(super) fn new_device(&mut self, tracks: Vec<Track>) {
        self.device.creating = true;
        self.dialog = Some(Dialog::NewPlaylist {
            title: String::new(),
            tracks,
        });
    }
    pub(super) fn pick_device(&mut self, tracks: Vec<Track>) {
        if tracks.is_empty() {
            return;
        }
        self.device.picker = true;
        let mut ticks = Ticks::new(if tracks.len() == 1 {
            Membership::Known
        } else {
            Membership::AddOnly
        });
        if tracks.len() == 1 {
            for card in &self.device.cards {
                if let Target::Playlist(id) = &card.target
                    && self
                        .opened(id)
                        .is_some_and(|o| o.c.tracks.iter().any(|t| t.id == tracks[0].id))
                {
                    ticks.put_back(id);
                }
            }
        }
        self.dialog = Some(Dialog::PickPlaylist {
            tracks,
            query: String::new(),
            ticks,
        });
    }
    pub(super) fn create_device(&mut self, title: &str, tracks: &[Track]) -> bool {
        let Some(key) = self.device_change(|db| create(db, title, tracks)) else {
            return false;
        };
        self.toast(crate::tr!("device-created"));
        if tracks.is_empty() {
            self.go(Page::Playlist(format!("{PREFIX}{key}")));
        }
        true
    }
    pub(super) fn save_device(
        &mut self,
        tracks: &[Track],
        added: &[String],
        removed: &[String],
    ) -> bool {
        if added.is_empty() && removed.is_empty() {
            return true;
        }
        let ok = self
            .device_change(|db| {
                for id in added {
                    edit(db, number(id)?, |l| {
                        append(&mut l.tracks, tracks);
                        Ok(())
                    })?;
                }
                for id in removed {
                    edit(db, number(id)?, |l| {
                        l.tracks.retain(|t| !tracks.iter().any(|x| x.id == t.id));
                        Ok(())
                    })?;
                }
                Ok(())
            })
            .is_some();
        if ok {
            self.toast(crate::tr!("status-playlists-updated"));
        }
        ok
    }
    pub(super) fn device_like(&mut self, tracks: &[Track], yes: bool) {
        let ids = [LIKES.to_owned()];
        if yes {
            self.save_device(tracks, &ids, &[]);
        } else {
            self.save_device(tracks, &[], &ids);
        }
    }
    pub(super) fn rename_device(&mut self, id: &str, title: &str, description: &str) -> bool {
        self.device_change(|db| {
            ensure!(id != LIKES && !title.trim().is_empty(), "reserved or empty");
            edit(db, number(id)?, |l| {
                l.title = title.trim().into();
                l.description = description.into();
                Ok(())
            })
        })
        .is_some()
    }
    pub(super) fn delete_device(&mut self, id: &str) {
        if self
            .device_change(|db| {
                ensure!(
                    id != LIKES
                        && db.execute("DELETE FROM device_lists WHERE id=?1", [number(id)?])? == 1,
                    "reserved or missing"
                );
                Ok(())
            })
            .is_some()
        {
            self.go(Page::Library(LibTab::Playlists));
            for history in [&mut self.back, &mut self.forward] {
                history.retain(|p| !matches!(p,Page::Playlist(key) if key==id));
            }
            self.selection.clear();
        }
    }
    pub(super) fn device_remove(&mut self, id: &str, rows: &[usize]) {
        let tracks: Vec<_> = self
            .lists
            .get(id)
            .into_iter()
            .flat_map(|o| rows.iter().filter_map(|&i| o.c.tracks.get(i).cloned()))
            .collect();
        if self.save_device(&tracks, &[], &[id.to_owned()]) {
            self.selection.clear();
        }
    }
    pub(super) fn device_move(&mut self, id: &str, from: usize, gap: usize, song: &str) {
        if self
            .device_change(|db| {
                edit(db, number(id)?, |l| {
                    ensure!(
                        gap <= l.tracks.len() && l.tracks.get(from).is_some_and(|t| t.id == song),
                        "stale row"
                    );
                    let track = l.tracks.remove(from);
                    l.tracks.insert(gap - usize::from(gap > from), track);
                    Ok(())
                })
            })
            .is_some()
        {
            self.selection.clear();
        }
    }
}
#[cfg(test)]
mod tests {
    use super::*;
    fn track(id: &str) -> Track {
        Track {
            id: id.into(),
            title: format!("곡 {id}"),
            ..Default::default()
        }
    }
    #[test]
    fn restart_rename_and_rollback() {
        let dir = std::env::temp_dir().join(format!("coda-playlists-{}", std::process::id()));
        let (key, _) = transaction(&dir, |db| {
            create(db, "  출근길  ", &[track("a"), track("b"), track("a")])
        })
        .unwrap();
        transaction(&dir, |db| {
            edit(db, key, |l| {
                assert_eq!(l.title, "출근길");
                l.title = "밤".into();
                l.tracks.swap(0, 1);
                Ok(())
            })
        })
        .unwrap();
        let failed: Result<((), _)> = transaction(&dir, |db| {
            edit(db, key, |l| {
                l.tracks.clear();
                Ok(())
            })?;
            anyhow::bail!("cancel")
        });
        assert!(failed.is_err());
        let c = export(&dir, &format!("{PREFIX}{key}")).unwrap();
        assert_eq!(c.title, "밤");
        assert_eq!(
            c.tracks.iter().map(|s| s.id.as_str()).collect::<Vec<_>>(),
            ["b", "a"]
        );
        assert_eq!(c.set_ids.len(), 2);
        assert!(number("PLonline").is_err());
        std::fs::remove_file(dir.join("playlists.sqlite3")).unwrap();
        let _ = std::fs::remove_dir(dir);
    }
}
