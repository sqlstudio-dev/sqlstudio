# SQLStudio film studio

Requires Node ≥22.12. This project was tested with Node 24.17, TypeScript 5.9.3, React 19.2.8 and matching Remotion 4.0.549 packages. From this directory run `npm ci`, `npm run assets:prepare`, then `npm run studio`. Remotion uses its platform FFmpeg binaries. Set REMOTION_BROWSER to an installed Chromium headless shell for offline rendering. FFMPEG_PATH and FFPROBE_PATH override the encoder and probe.

| Task | Command |
|---|---|
| Stage approved footage, screenshots, music, effects and voice by content hash | `npm run assets:prepare` |
| Process a raw MP4 without its audio or metadata | `npm run assets:prepare -- --process=connections.mp4` |
| Verify files, durations, hashes and license entries | `npm run assets:validate` |
| Validate English launch takes | `npm run assets:validate -- --require-voice=en --scenes=intro,problem,modeling,migrations,editor,visualization,ai,outro` |
| Check types and timing regressions | `npm run typecheck` and `npm test` |
| Complete half-scale review | `npm run preview` |
| Inspect frame 480 or a Polish vertical preview | `npm run preview -- --still=480` or `npm run preview -- --lang=pl --format=vertical` |
| Master selected composition | `npm run render:launch`, `render:overview`, `render:modeling`, `render:migrations`, `render:short` |
| Platform master | `npm run render:youtube`, `render:linkedin`, `render:instagram`, `render:website` |
| All ten compositions | `npm run render:all` |
| UHD or alternate cut | `npm run render:launch -- --format=uhd` or `npm run render:youtube -- --cut=DatabaseWorkflow` |

Each abbreviated script name in the table takes the same `npm run` prefix. Supported format overrides are landscape (1920×1080), uhd (3840×2160), square (1080×1080) and vertical (1080×1920). All use 30 fps. Master exports use H.264, yuv420p and AAC when audio is present. Files go to ../output/{platform}; review media goes to ../previews.

Scene durations, cuts and mix values live in config/video.json. Bilingual copy is in ../narration/scripts. The editor uses src/utils/directions.ts to resolve shot IDs, select localized headings and flag required movement. If an action clip ends, a real still can hold the remaining frames. Preview identifies missing captures. Master rendering checks every shot before encoding. The approved English tracks may extend shorter alternate cuts so words finish naturally.

### Voice and audio rights

Copy .env.example to .env and configure voice IDs. The default script generates English. After explicit spend approval, run `npm run narration:generate:en -- --scene=editor --approve-cost`. Polish uses `npm run narration:generate:pl -- --scene=editor --approve-cost`. Omitting the scene selects every script in that language, including standalone showcases. `--force` requests a new take. A take is cached by text, voice, model, format and speech settings. Asset preparation measures duration with ffprobe. The film uses the same scene text for captions and extends the timeline if needed. Frame-based envelopes fade the music around speech. The render works with an empty audio library.

Record rights in ../music/licenses.json and ../sound-effects/licenses.json. Supply the title, author, source and license URLs, confirmed commercial use, attribution decision and text if required, date, Content ID status, and certificate filename if available. Configure one active music bed. Sound cues match file stems such as logo-reveal and whoosh-soft. Retain the source license separately and confirm standalone redistribution rights before adding audio binaries to Git. Large recordings, generated footage, private credentials and licensed sound are excluded from Git. Local reproduction of masters requires the media library. Git LFS is optional and has not been configured.

[Remotion documentation](https://www.remotion.dev/docs/) · [ElevenLabs speech API](https://elevenlabs.io/docs/api-reference/text-to-speech/convert) · [Remotion licensing](https://www.remotion.dev/license).
