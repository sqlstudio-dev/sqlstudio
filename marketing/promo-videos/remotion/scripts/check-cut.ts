import config from '../config/video.json';
import {directions} from '../src/utils/directions';
import {assets, timeline, type Cut} from '../src/utils/timeline';
import {option} from './shared';

const cut = process.argv[2];
const language = option('lang') ?? 'en';
if (!Object.hasOwn(config.cuts,cut) || (language !== 'en' && language !== 'pl')) throw Error('Unsupported cut or language');
for (const segment of timeline(cut as Cut,language)) {
  const {mark, shots = []} = directions[segment.scene];
  if (mark && !assets.visuals.logo) throw Error('Missing product logo');
  for (const [i,shot] of shots.entries()) {
    const start = Math.round(shot.at * segment.duration);
    const end = Math.round((shots[i+1]?.at ?? 1) * segment.duration);
    const available = shot.assets.map(id=>({id,asset:assets.visuals[id]})).filter(x=>x.asset);
    const hasMotion = available.some(x=>x.asset.kind === 'video' && (x.asset.duration ?? 0)*config.fps > (x.id === 'database-modeling' ? start : 0));
    const covered = available.some(({id,asset})=>asset.kind === 'image' || Math.floor((asset.duration ?? 0)*config.fps) >= (id === 'database-modeling' ? end : end-start));
    if (!covered || (shot.motion && !hasMotion)) throw Error('Missing shot coverage for '+segment.scene+' / '+shot.label[0]);
  }
}
console.log(cut+' has coverage for all shots.');
