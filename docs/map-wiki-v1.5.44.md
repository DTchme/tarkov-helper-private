# English Wiki map refresh — v1.5.44

Reviewed on 2026-11-29. [Customs](https://escapefromtarkov.fandom.com/wiki/Customs) (363971) and [Lighthouse](https://escapefromtarkov.fandom.com/wiki/Lighthouse) (367830) determine extraction names, factions and requirements. On [Map:Customs](https://escapefromtarkov.fandom.com/wiki/Map:Customs) (368843) and [Map:Lighthouse](https://escapefromtarkov.fandom.com/wiki/Map:Lighthouse) (368856), the map frame and PMC, Scav and transit entries were unchanged after resolving the category IDs. Keep the existing world coordinates and floors. Only transit requirements and review metadata changed in the catalog. RUAF remains PvE-only and unconfirmed.

The Wiki's new numeric IDs are resolved from the category label and icon. In particular, the PMC extraction and PMC spawn groups use the same label but different icons. The fingerprint is based on the resolved category, position and popup, so renumbering a category alone does not trigger a review warning.

Restore five pickup points already present in a prior asset DB, matched by the stable game quest ID, map, pickup wording and current Wiki guide:

- [Chemical - Part 2](https://escapefromtarkov.fandom.com/wiki/Chemical_-_Part_2), revision 366075: two distinct pickups in room 220 on Customs.
- [Wet Job - Part 4](https://escapefromtarkov.fandom.com/wiki/Wet_Job_-_Part_4), revision 367461: flash drive in the resort administration office on Shoreline.
- [Wet Job - Part 5](https://escapefromtarkov.fandom.com/wiki/Wet_Job_-_Part_5), revision 367462: hard drive in east wing room 328 on Shoreline.
- [TerraGroup Employee](https://escapefromtarkov.fandom.com/wiki/TerraGroup_Employee), revision 367726: flash drive in Sanitar's room on The Lab.

The repair changes missing coordinates only and never rewrites objective IDs or accesses the player DB. An ambiguous match, a different map, or a changed Wiki guide blocks the repair. The ordinary objective-metadata warning is independent of recovery of a map pin.
