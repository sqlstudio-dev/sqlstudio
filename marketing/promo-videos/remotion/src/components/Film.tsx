import type {ComponentType} from 'react';
import {AbsoluteFill, Audio, Loop, Sequence, staticFile, useCurrentFrame, useVideoConfig} from 'remotion';
import config from '../../config/video.json';
import {theme} from '../utils/theme';
import {Intro} from '../scenes/Intro';
import {Problem} from '../scenes/Problem';
import {Solution} from '../scenes/Solution';
import {ProductDemo} from '../scenes/ProductDemo';
import {AIShowcase} from '../scenes/AIShowcase';
import {FeatureShowcase} from '../scenes/FeatureShowcase';
import {DatabaseWorkflow} from '../scenes/DatabaseWorkflow';
import {DatabaseModeling} from '../scenes/DatabaseModeling';
import {DatabaseMigration} from '../scenes/DatabaseMigration';
import {SceneFade} from '../transitions/SceneFade';
import {Outro} from '../scenes/Outro';
import {assets, timeline, type Cut, type FilmProps, type SceneKey, type Segment} from '../utils/timeline';
import type {SceneProps} from './sceneTypes';

const scenes: Record<SceneKey,ComponentType<SceneProps>> = {
  intro: Intro, problem: Problem, modeling: DatabaseModeling, migrations: DatabaseMigration,
  editor: ProductDemo, visualization: FeatureShowcase, ai: AIShowcase, outro: Outro, solution: Solution, workflow: DatabaseWorkflow,
  'modeling-overview': DatabaseModeling, 'modeling-relationships': DatabaseModeling, 'modeling-edit': DatabaseModeling,
  'modeling-fulfillment': DatabaseModeling, 'modeling-ddl': DatabaseModeling,
  'migrations-source': DatabaseMigration, 'migrations-mapping': DatabaseMigration, 'migrations-review': DatabaseMigration,
  'migrations-transfer': DatabaseMigration,
};

export function musicLevel(f: number, fps: number, end: number, segments: Segment[]) {
  const edge = Math.max(0, Math.min(1, f / fps, (end - 1 - f) / fps));
  let duck = 0;
  for (const {from, voice} of segments) {
    if (!voice) continue;
    const voiceEnd = from + Math.ceil(voice.duration * fps);
    const attack = (f - from + fps * 0.22) / (fps * 0.22);
    const release = 1 - (f - voiceEnd) / (fps * 0.48);
    duck = Math.max(duck, Math.min(1, attack, release));
  }
  return edge * (config.audio.music + (config.audio.ducked - config.audio.music) * duck);
}

const cues: Partial<Record<SceneKey,string>> = {intro:'logo-reveal', editor:'click', visualization:'data-pulse', ai:'rise', outro:'success'};

export function Film({cut,language}: FilmProps & {cut:Cut}) {
  const f = useCurrentFrame();
  const {fps,durationInFrames} = useVideoConfig();
  const segments = timeline(cut, language);
  return <AbsoluteFill style={{background:theme.background}}>
    {assets.music && <Loop durationInFrames={Math.max(1,Math.floor(assets.music.duration * fps))}>
      <Audio src={staticFile(assets.music.src)} volume={musicLevel(f,fps,durationInFrames,segments)}/>
    </Loop>}
    {segments.map(segment => {
      const Scene = scenes[segment.scene];
      const effect = assets.effects[cues[segment.scene] ?? 'whoosh-soft'];
      return <Sequence key={segment.from} from={segment.from} durationInFrames={segment.duration} name={segment.scene}>
        <SceneFade duration={segment.duration}><Scene segment={segment} language={language}/></SceneFade>
        {segment.voice && <Audio src={staticFile(segment.voice.src)} volume={config.audio.narration}/>}
        {effect && <Audio src={staticFile(effect.src)} volume={config.audio.effects}/>}
      </Sequence>;
    })}
  </AbsoluteFill>;
}
