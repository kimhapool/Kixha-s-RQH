# Cat Unit Studio · Graphic UI

The editor uses an artbook cover above a compact editing workspace. The illustration is a locally stored, transparent project asset (`assets/studio-ensemble.png`), generated for this interface from the existing app icon as a loose palette and shape reference. It contains no text; the app draws all live labels.

## Visual rules

- Ink `#1C292D`, paper `#F0F0E9`, electric lime `#D6F265`.
- Large Korean title in the masthead; Bahnschrift for the English studio mark.
- Square edged controls, numbered catalog rows with rarity dots, and narrow paper panels with an ink top rule.
- The character catalog, settings, queue, and export controls remain in their established positions. Name and evolution form share a row to keep the stat editor visible.
- Hover, focus, selection, disabled, loading, and error states follow the same palette.

## QA

Review the built EXE at its default 1400×860 window and minimum 1080×700 window. Confirm labels render in Korean, the art does not cover the title, the catalog scrolls, tabs and save/clone controls remain reachable, and the status bar reports import/export work.
