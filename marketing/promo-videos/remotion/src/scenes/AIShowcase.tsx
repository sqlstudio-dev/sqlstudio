import {SceneCard} from '../components/SceneCard';
import type {SceneProps} from '../components/sceneTypes';
import {directions} from '../utils/directions';

export function AIShowcase(props: SceneProps) {
  return <SceneCard {...props} direction={directions[props.segment.scene]}/>;
}
