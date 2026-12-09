import config from '../../config/video.json';
import media from '../../public/assets.json';
import en from '../../../narration/scripts/en.json';
import pl from '../../../narration/scripts/pl.json';

export type Language = 'en' | 'pl';
export type SceneKey = keyof typeof en;
export type Cut = keyof typeof config.cuts;
export type Format = keyof typeof config.formats;
export type FilmProps = {language: Language; format: Format};
export type Clip = {src: string; duration: number};
export type Visual = {src: string; kind: 'video' | 'image'; duration?: number};
export type Assets = {
  visuals: Record<string, Visual>;
  narration: Record<Language, Record<string, Clip>>;
  music?: Clip;
  effects: Record<string, Clip>;
};
// JSON imports widen string literals, so narrow the discriminator at this boundary.
function parseVisuals(input: Record<string, {src: string; kind: string; duration?: number}>): Assets['visuals'] {
  return Object.fromEntries(Object.entries(input).map(([id, visual]) => {
    const {kind} = visual;
    if (kind !== 'video' && kind !== 'image') throw new Error('Unsupported asset kind for ' + id);
    return [id, {...visual, kind}];
  }));
}
export const assets: Assets = {...media, visuals: parseVisuals(media.visuals)};
export const scripts: Record<Language, Record<SceneKey, string>> = {en, pl};
export const defaultProps: FilmProps = {language: 'en', format: 'landscape'};

export function timeline(cut: Cut, language: Language, voices: Assets['narration'] = assets.narration) {
  let end = 0;
  return config.cuts[cut].map(({scene, seconds}) => {
    if (!Object.hasOwn(en, scene)) throw new Error('Unknown narration key ' + scene);
    const key = scene as SceneKey;
    const voice = voices[language][key];
    const duration = Math.max(Math.round(seconds * config.fps), voice ? Math.ceil((voice.duration + 0.25) * config.fps) : 0);
    const from = end;
    end += duration;
    return {scene: key, from, end, duration, voice};
  });
}
export type Segment = ReturnType<typeof timeline>[number];
