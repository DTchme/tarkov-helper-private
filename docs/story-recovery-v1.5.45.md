# Preserve existing data across app updates

The release package ships default files under `Assets/Seed`, never at the writable `Assets/tarkov_data.db`, `Assets/db_version.txt`, or `Assets/DB/Data/map_configs.json` paths. On a new installation, startup seeds missing data atomically without overwriting existing files. This also protects installs that receive the new ZIP through the old updater.

`story_chapters_recovery.json` restores six story chapters that were missing after an update overwrote the master DB. It is generated with `tools/build_story_recovery.py` from the verified pre-overwrite snapshot. The chapter revisions were again verified against the English Wiki on 2026-12-03. Recovery keeps original quest and objective IDs, adds only missing chapter goals, and skips chapters with newer source revisions or existing goals. It never uses the player DB.

The live Wiki updater discovers chapter pages through [Category:Story chapters](https://escapefromtarkov.fandom.com/wiki/Category:Story_chapters), in addition to its regular quest and recent-change queries. The diagnostic count can rise when restored objectives again become visible to the audit; this is not a new location error.
