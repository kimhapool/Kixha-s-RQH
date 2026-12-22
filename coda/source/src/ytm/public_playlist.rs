//! Public playlists occasionally have no rows, or just a handful of rows, on
//! Music while the public YouTube playlist lists the rest. Read only the list
//! itself, never its recommendation shelves. This path carries no account.
use super::*;
const PREFIX: &str = "coda-public:";

pub(super) fn eligible(id: &str) -> bool {
    ["RDCL", "PL", "OLAK5uy", "UU"]
        .iter()
        .any(|prefix| id.starts_with(prefix))
        && id
            .bytes()
            .all(|b| b.is_ascii_alphanumeric() || matches!(b, b'_' | b'-'))
}
pub(super) fn continuation(token: &str) -> Option<&str> {
    token.strip_prefix(PREFIX)
}

fn video(item: &Value, id: &str) -> Option<Track> {
    let lock = &item["lockupViewModel"];
    let meta = &lock["metadata"]["lockupMetadataViewModel"];
    let ep =
        &lock["rendererContext"]["commandContext"]["onTap"]["innertubeCommand"]["watchEndpoint"];
    if ep["playlistId"]
        .as_str()
        .is_some_and(|list| list != id && !id.is_empty())
    {
        return None;
    }
    let img = &lock["contentImage"]["thumbnailViewModel"];
    let old = &item["playlistVideoRenderer"];
    if old["isPlayable"] == false {
        return None;
    }
    let vid = lock["contentId"]
        .as_str()
        .or_else(|| old["videoId"].as_str())?;
    if vid.len() != 11
        || !vid
            .bytes()
            .all(|b| b.is_ascii_alphanumeric() || matches!(b, b'_' | b'-'))
    {
        return None;
    }
    let title = meta["title"]["content"]
        .as_str()
        .map(str::to_owned)
        .or_else(|| old["title"]["simpleText"].as_str().map(str::to_owned))
        .or_else(|| text(&old["title"]))?;
    let byline = &meta["metadata"]["contentMetadataViewModel"]["metadataRows"][0]["metadataParts"]
        [0]["text"];
    let artist = byline["content"]
        .as_str()
        .map(str::to_owned)
        .or_else(|| old["shortBylineText"]["simpleText"].as_str().map(str::to_owned))
        .or_else(|| text(&old["shortBylineText"]));
    let artists = artist
        .map(|name| Link { name, id: None })
        .into_iter()
        .collect();
    let seconds = arr(&img["overlays"])
        .iter()
        .flat_map(|o| arr(&o["thumbnailBottomOverlayViewModel"]["badges"]))
        .filter_map(|b| b["thumbnailBadgeViewModel"]["text"].as_str())
        .find_map(parse_duration)
        .or_else(|| old["lengthSeconds"].as_str()?.parse().ok());
    let covers = if old.is_null() {
        arr(&img["image"]["sources"])
            .iter()
            .filter_map(|thumb| {
                Some(Thumb {
                    url: thumb["url"].as_str()?.to_owned(),
                    width: thumb["width"].as_u64()? as u32,
                    height: thumb["height"].as_u64()? as u32,
                })
            })
            .collect()
    } else {
        thumbs(old)
    };
    Some(Track {
        id: vid.to_owned(),
        title,
        artists,
        thumbs: covers,
        duration: seconds,
        ..Track::default()
    })
}

fn rows(items: &[Value], id: &str, tracks: &mut Vec<Track>, next: &mut Option<String>) {
    for item in items {
        if let Some(children)=item["itemSectionRenderer"]["contents"].as_array().or_else(||item["playlistVideoListRenderer"]["contents"].as_array()){
            rows(children,id,tracks,next);
        }else if let Some(token)=item["continuationItemViewModel"]["continuationCommand"]["innertubeCommand"]["continuationCommand"]["token"].as_str()
            .or_else(||item["continuationItemRenderer"]["continuationEndpoint"]["continuationCommand"]["token"].as_str()){
            *next=Some(format!("{PREFIX}{token}"));
        }else if let Some(track)=video(item,id){tracks.push(track);}
    }
}

pub(super) fn first(v: &Value, id: &str) -> Option<(Collection, Option<String>, Option<u64>)> {
    let meta = &v["metadata"]["playlistMetadataRenderer"];
    let title = meta["title"].as_str()?.to_owned();
    let tabs = arr(&v["contents"]["twoColumnBrowseResultsRenderer"]["tabs"]);
    let tab = tabs
        .iter()
        .find(|t| t["tabRenderer"]["selected"] == true)
        .or_else(|| tabs.first())?;
    let mut tracks = vec![];
    let mut next = None;
    rows(
        arr(&tab["tabRenderer"]["content"]["sectionListRenderer"]["contents"]),
        id,
        &mut tracks,
        &mut next,
    );
    let thumbs = tracks.first()?.thumbs.clone();
    let count = next.is_none().then_some(tracks.len() as u64);
    let set_ids = vec![None; tracks.len()];
    let list = Collection {
        id: id.to_owned(),
        is_album: false,
        save_id: None,
        mix: None,
        title,
        subtitle: "YouTube".into(),
        artists: vec![],
        description: meta["description"].as_str().map(str::to_owned),
        thumbs,
        count,
        tracks,
        album_credit_videos: vec![],
        set_ids,
        owned: false,
        sorts: vec![],
        suggestions_token: None,
    };
    Some((list, next, count))
}
pub(super) fn more(v: &Value) -> anyhow::Result<(Vec<Track>, Vec<Option<String>>, Option<String>)> {
    let mut tracks = vec![];
    let mut next = None;
    let items = ["onResponseReceivedActions", "onResponseReceivedEndpoints"]
        .into_iter()
        .flat_map(|k| arr(&v[k]))
        .find_map(|a| a["appendContinuationItemsAction"]["continuationItems"].as_array())
        .ok_or_else(|| anyhow::anyhow!("missing public playlist continuation"))?;
    rows(items, "", &mut tracks, &mut next);
    let set_ids = vec![None; tracks.len()];
    Ok((tracks, set_ids, next))
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn public_page_excludes_other_shelves_and_tracks_continuations() {
        assert!(!eligible("LM") && !eligible("coda.device.1") && eligible("PLabc"));
        let row = json!({"lockupViewModel":{"contentId":"abcdefghijk","metadata":{"lockupMetadataViewModel":{"title":{"content":"Ocean"}}}}});
        let old = json!({"playlistVideoRenderer":{"videoId":"12345678901","title":{"simpleText":"Lake"},"lengthSeconds":"211"}});
        let more_item = json!({"continuationItemViewModel":{"continuationCommand":{"innertubeCommand":{"continuationCommand":{"token":"next"}}}}});
        let tab = json!({"tabRenderer":{"content":{"sectionListRenderer":{"contents":[{"itemSectionRenderer":{"contents":[row,{"shelfRenderer":{"contents":[old.clone()]}}]}},more_item]}}}});
        let v = json!({"metadata":{"playlistMetadataRenderer":{"title":"Blue"}},"contents":{"twoColumnBrowseResultsRenderer":{"tabs":[tab]}}});
        let (c, t, _) = first(&v, "PLabc").unwrap();
        assert!(!c.owned);
        assert_eq!(c.tracks.len(), 1);
        assert_eq!(c.tracks[0].title, "Ocean");
        assert_eq!(continuation(t.as_deref().unwrap()), Some("next"));
        let (tail,ids,n)=more(&json!({"onResponseReceivedActions":[{"appendContinuationItemsAction":{"continuationItems":[old]}}]})).unwrap();
        assert_eq!(tail[0].duration, Some(211));
        assert_eq!(ids, vec![None]);
        assert!(n.is_none());
    }
}
