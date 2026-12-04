# Zurvan Windows wallpaper provider selection

The Desktop Wallpaper Manager now supports **three** image sources:
Wallhaven, Openverse and Wikimedia Commons. No web-page scraping or
geolocation-based block bypass is used. The HTTP requests originate on the
user's own computer, so network reachability reflects their local DNS,
firewall, country restrictions and proxy settings.

## Search

- Source selector: Auto (recommended), Wallhaven, Openverse, Wikimedia Commons.
- A lightweight asynchronous probe displays which source APIs are currently
  reachable and suggests a preferred one. API reachability is not a guarantee
  that third-party image CDNs or all image files are reachable.
- Auto uses the first provider that returns suitable images. A reachability
  probe on the user's device prioritizes currently accessible sources for two
  minutes; without a fresh probe it tries Wallhaven -> Openverse -> Wikimedia.
  Failed searches and providers with no matching high-resolution images are
  skipped. Timeout per attempt: 7 seconds.
- Paginated browsing remains pinned to the source selected by the first
  successful search to avoid mixing pages from different providers. A fresh
  search reevaluates the order and connectivity.
- General, Anime and People are **Wallhaven categories**, not universal
  classifications. With the other sources, Anime/People adds a search hint.
- Only thumbnail URLs are loaded while browsing. Full-resolution downloads
  occur only when the user clicks Download or Download & Apply.
- Minimum dimensions follow the user's display; maximum image download size
  is 40 MiB. Unsupported formats are rejected.

## Files and attribution

- Existing images and sidecar metadata are preserved. No prior folder is
  deleted or migrated by this feature.
- New files use source-prefixed unique IDs and a stable category folder.
- Metadata records provider, attribution/license text and license/source
  page URL so users can inspect usage rights.
- Search cards show the source, attribution/license when available, and a
  link to the original page.
- Content on Openverse/Commons may require creator attribution or have
  license-specific terms. **Download does not automatically confer use rights.**

## Test / regression checklist

- Block Wallhaven; Auto must find Openverse or Wikimedia results when available.
- Block Openverse; manual Openverse should show an error, not crash.
- All unavailable; show a clear empty/error state and preserve local gallery.
- Change source and restart search; pagination must restart at page one.
- Browse without downloading: no full-size image should be saved.
- Download from each provider; sidecar metadata must contain actual source.
- Reopen Gallery: General, Anime and People filters still work;
  older tag-folder images remain in Legacy.
- Run `tools/tests/check-wallpaper-sources.ps1` and
  `tools/tests/check-local-gallery-layout.ps1` on Windows.
