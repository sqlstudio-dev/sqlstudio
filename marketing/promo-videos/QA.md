# Production and verification record

Windows browser build on features/endless-editor at f283e630. The authoritative production project is at the Git root under marketing/. The shared application uses React/TypeScript and FastAPI with three native host implementations. This run exercised the shared browser UI on Windows.

### Runtime evidence

The demo initialized a private loopback MySQL 8.4.1 data directory and a temporary connection/model library. Its synthetic schema has 20 tables and 26 foreign keys. The native model passed the application's engineering endpoint with zero issues and a 7,174-character SQL script. Browser capture exercised the modeling canvas, locating orders, adding dispatch_priority in the offline table designer, navigation to shipments and forward SQL inspection.

The migration used two disposable profiles on that server. The real wizard mapped commerce_demo to commerce_copy, converted the plan, checked the target, created objects, analyzed and approved the copy, and executed it. The final result showed 55 copied rows, all 20 table counts passed and 14 deferred foreign-key groups succeeded. The driver timed out clicking an already-disabled Save button after capturing the completed copy. The count and constraint results were read from the application before that timeout. The earlier rehearsal stopped before target creation when it looked for the wrong schema label.

The editor executed queries over the same fixture. It displayed query history, stock totals, time series, statistics and read-only polling, and exercised chart image export. The source recordings are browser captures. Model and grid stills were captured at 2560×1440. Action clips were recorded at 1600×900. The polling stream had gray padding from fullscreen capture, which was trimmed to its 800×600 active region. Close-ups of the designer and migration wizard use crops of original application screenshots.

### Audio

The connected ElevenLabs service generated one take per English launch scene with the supplied English voice and eleven_multilingual_v2. Eight completed generations reported 749 credits total. Audio was downloaded locally and measured with ffprobe. The files are 44.1 kHz, 128 kb/s MP3. The resulting launch file contains AAC audio. The public example holds only non-secret settings. Commercial voice-plan rights require the producer's account records. The Polish and extended scene scripts are present. Unique extended scenes and Polish narration have no generated voice. Alternate English cuts reuse the available launch lines. The music registry includes the supplied Pixabay background track. The sound-effects registry is empty.

### Commands and results

Run from marketing/promo-videos/remotion unless another directory is named below. The capture machine used its installed Chromium headless shell for REMOTION_BROWSER. An initial Edge launch exited before rendering. Direct sandboxed tsx hit a Windows account lookup error; the approved local run completed.

| Command | Result |
|---|---|
| npm ci --offline --no-audit --no-fund | 246 packages installed from the locked graph. npm reported that esbuild's postinstall was blocked. The verified renderer ran with the installed platform binary. |
| npm run assets:prepare | 17 visual IDs and 8 narration clips. Prepared media is content-addressed. |
| npm run assets:validate -- --final --require-voice=en --scenes=intro,problem,modeling,migrations,editor,visualization,ai,outro | 26 prepared files and both license registries validated after the music fix. |
| npm run typecheck and npm test | Strict TypeScript passed; both timing regression tests passed. |
| npm run preview | Complete 2250-frame English review at 960×540. |
| npm run render:all | Ten registered cuts, each with a per-shot final coverage check. |
| npm run render:linkedin and npm run render:youtube -- --cut=FeatureDemo | Exact 60-second condensed and editor cuts using adjusted scene budgets. |
| npm run render:launch -- --lang=pl --format=uhd --still=480 | Polish 3840×2160 full-resolution still from the model relationship close-up. |
| ext/endless.editor/web: npm run build and npm test | Production build passed with a size warning; 319 frontend tests passed, one suite skipped. |
| ext/endless.editor/backend: .venv/Scripts/python -m unittest discover -s tests | 285 tests ran, 19 skipped. Opt-in external services and connectors were outside this test run. |

### Picture and sound review

The launch contact sheet samples each scene 0.4 seconds after its start, at its midpoint and 0.4 seconds before its end. The overview sheet also samples the dedicated modeling and migration sequences. Polish UHD, square and vertical frames were inspected for framing and captions. The browser notebooks, diagrams and results are genuine capture material. The AI graphic is labeled as planned. The complete launch master decoded through FFmpeg. Its 1920×1080 H.264 stream contains 2250 frames at 30 fps. A mono PCM check of the review mix measured a −5.09 dBFS sample peak and zero full-scale samples. Human real-time listening, account-specific license clearance and publishing approval remain open. No external publication took place.

[Launch frame sheet](previews/launch-contact-sheet.jpg) · [Overview frame sheet](previews/overview-contact-sheet.jpg) · [Capture checklist](storyboards/recording.md).

### Source and review files added

Generated masters, local voice files, recordings and dependencies are excluded from this Git inventory.

~~~text
marketing/.gitignore
marketing/AGENTS.md
marketing/README.md
marketing/banners/linkedin/.gitkeep
marketing/banners/website/.gitkeep
marketing/banners/youtube/.gitkeep
marketing/branding/brand-guidelines.md
marketing/branding/colors.json
marketing/branding/fonts/.gitkeep
marketing/branding/logos/logo.png
marketing/campaigns/product-launch/README.md
marketing/campaigns/product-launch/messaging.md
marketing/campaigns/product-launch/storyboard.md
marketing/campaigns/product-launch/strategy.md
marketing/promo-videos/QA.md
marketing/promo-videos/README.md
marketing/promo-videos/demo-data/modeling/README.md
marketing/promo-videos/demo-data/modeling/commerce.sqlmodel
marketing/promo-videos/demo-data/modeling/schema.sql
marketing/promo-videos/demo-data/modeling/seed.sql
marketing/promo-videos/music/licenses.json
marketing/promo-videos/narration/en/.gitkeep
marketing/promo-videos/narration/pl/.gitkeep
marketing/promo-videos/narration/scripts/en.json
marketing/promo-videos/narration/scripts/pl.json
marketing/promo-videos/output/instagram/.gitkeep
marketing/promo-videos/output/linkedin/.gitkeep
marketing/promo-videos/output/website/.gitkeep
marketing/promo-videos/output/youtube/.gitkeep
marketing/promo-videos/output/youtube/ProductLaunch-pl-uhd-480.png
marketing/promo-videos/previews/.gitkeep
marketing/promo-videos/previews/launch-contact-sheet.jpg
marketing/promo-videos/previews/overview-contact-sheet.jpg
marketing/promo-videos/recordings/processed/.gitkeep
marketing/promo-videos/recordings/raw/.gitkeep
marketing/promo-videos/remotion/.env.example
marketing/promo-videos/remotion/.gitignore
marketing/promo-videos/remotion/README.md
marketing/promo-videos/remotion/config/product.json
marketing/promo-videos/remotion/config/theme.json
marketing/promo-videos/remotion/config/video.json
marketing/promo-videos/remotion/package-lock.json
marketing/promo-videos/remotion/package.json
marketing/promo-videos/remotion/public/.gitkeep
marketing/promo-videos/remotion/remotion.config.ts
marketing/promo-videos/remotion/scripts/check-cut.ts
marketing/promo-videos/remotion/scripts/generate-narration.ts
marketing/promo-videos/remotion/scripts/prepare-assets.ts
marketing/promo-videos/remotion/scripts/render-all.ts
marketing/promo-videos/remotion/scripts/shared-licenses.ts
marketing/promo-videos/remotion/scripts/shared.ts
marketing/promo-videos/remotion/scripts/timeline.test.ts
marketing/promo-videos/remotion/scripts/validate-assets.ts
marketing/promo-videos/remotion/src/Root.tsx
marketing/promo-videos/remotion/src/animations/reveal.ts
marketing/promo-videos/remotion/src/components/Film.tsx
marketing/promo-videos/remotion/src/components/SceneCard.tsx
marketing/promo-videos/remotion/src/components/Signal.tsx
marketing/promo-videos/remotion/src/components/sceneTypes.ts
marketing/promo-videos/remotion/src/compositions/AIShowcase.tsx
marketing/promo-videos/remotion/src/compositions/DatabaseWorkflow.tsx
marketing/promo-videos/remotion/src/compositions/FeatureDemo.tsx
marketing/promo-videos/remotion/src/compositions/MigrationShowcase.tsx
marketing/promo-videos/remotion/src/compositions/ModelingShowcase.tsx
marketing/promo-videos/remotion/src/compositions/ProductLaunch.tsx
marketing/promo-videos/remotion/src/compositions/ProductLaunch60.tsx
marketing/promo-videos/remotion/src/compositions/ProductOverview.tsx
marketing/promo-videos/remotion/src/compositions/SocialMediaShort.tsx
marketing/promo-videos/remotion/src/compositions/WebsiteHero.tsx
marketing/promo-videos/remotion/src/hooks/useLayout.ts
marketing/promo-videos/remotion/src/index.ts
marketing/promo-videos/remotion/src/scenes/AIShowcase.tsx
marketing/promo-videos/remotion/src/scenes/DatabaseMigration.tsx
marketing/promo-videos/remotion/src/scenes/DatabaseModeling.tsx
marketing/promo-videos/remotion/src/scenes/DatabaseWorkflow.tsx
marketing/promo-videos/remotion/src/scenes/FeatureShowcase.tsx
marketing/promo-videos/remotion/src/scenes/Intro.tsx
marketing/promo-videos/remotion/src/scenes/Outro.tsx
marketing/promo-videos/remotion/src/scenes/Problem.tsx
marketing/promo-videos/remotion/src/scenes/ProductDemo.tsx
marketing/promo-videos/remotion/src/scenes/Solution.tsx
marketing/promo-videos/remotion/src/transitions/SceneFade.tsx
marketing/promo-videos/remotion/src/utils/directions.ts
marketing/promo-videos/remotion/src/utils/theme.ts
marketing/promo-videos/remotion/src/utils/timeline.ts
marketing/promo-videos/remotion/tsconfig.json
marketing/promo-videos/sound-effects/licenses.json
marketing/promo-videos/storyboards/recording.md
marketing/screenshots/processed/connections.png
marketing/screenshots/processed/editor-results.png
marketing/screenshots/processed/live-polling.png
marketing/screenshots/processed/migration-execution.png
marketing/screenshots/processed/migration-mapping.png
marketing/screenshots/processed/migration-review.png
marketing/screenshots/processed/migration-setup.png
marketing/screenshots/processed/modeling-ddl.png
marketing/screenshots/processed/modeling-edit.png
marketing/screenshots/processed/modeling-fulfillment.png
marketing/screenshots/processed/modeling-overview.png
marketing/screenshots/processed/modeling-relationships.png
marketing/screenshots/processed/statistics.png
marketing/screenshots/processed/time-series.png
marketing/screenshots/raw/connections.png
marketing/screenshots/raw/editor-results.png
marketing/screenshots/raw/live-polling.png
marketing/screenshots/raw/migration-execution.png
marketing/screenshots/raw/migration-mapping.png
marketing/screenshots/raw/migration-review.png
marketing/screenshots/raw/migration-setup.png
marketing/screenshots/raw/modeling-ddl.png
marketing/screenshots/raw/modeling-edit.png
marketing/screenshots/raw/modeling-fulfillment.png
marketing/screenshots/raw/modeling-overview.png
marketing/screenshots/raw/modeling-relationships.png
marketing/screenshots/raw/statistics.png
marketing/screenshots/raw/time-series.png
marketing/screenshots/website/.gitkeep
marketing/social-media/facebook/.gitkeep
marketing/social-media/instagram/.gitkeep
marketing/social-media/linkedin/.gitkeep
marketing/social-media/youtube/.gitkeep
~~~

### Final export inventory

All ten MP4s were probed after encoding. Each video stream is H.264 at 30 fps.

| Master | Picture | Frames | Seconds |
|---|---|---:|---:|
| ProductLaunch | 1920×1080 | 2250 | 75 |
| ProductLaunch60 | 1080×1080 | 1800 | 60 |
| ProductOverview | 1920×1080 | 4680 | 156 |
| AIShowcase | 1920×1080 | 1080 | 36 |
| FeatureDemo | 1920×1080 | 1800 | 60 |
| DatabaseWorkflow | 1920×1080 | 1800 | 60 |
| ModelingShowcase | 1920×1080 | 1530 | 51 |
| MigrationShowcase | 1920×1080 | 1500 | 50 |
| SocialMediaShort | 1080×1920 | 834 | 27.8 |
| WebsiteHero | 1920×1080 | 489 | 16.3 |

The editor-side staging directory was retained because it acquired a music file and a locally edited license registry during verification. The file jonasblakewood-background-music-618629.mp3 has no embedded source or rights tags, and the registry contained an unquoted filename without license evidence at review time. The subsequent music fix used the Windows download metadata to recover the exact Pixabay CDN source and register the file under the Pixabay Content License.

### Background music verification

The 60.395-second music bed loops beneath the existing English narration. Windows Zone.Identifier identifies pixabay.com as the referrer and the audio CDN as the download host. The registry records the source URL and SHA-256. The standalone MP3 is Git-ignored. Content ID registration is unknown. The updated 75-second preview measured -21.96, -23.64 and -31.38 dBFS RMS in one-second speech gaps starting at 32, 54 and 65 seconds. The last measurement verifies music after the loop point.
