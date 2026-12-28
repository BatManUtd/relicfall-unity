export type ClientRole = 'player' | 'spectator';

export interface Vec3 {
  x: number;
  y: number;
  z: number;
}

export interface JoinPacket {
  type: 'JOIN';
  name: string;
  heroClass: 'hunter' | 'vanguard' | 'recon' | 'tech';
  role: ClientRole;
  roomId?: string;
}

export interface PingPacket {
  type: 'PING';
  clientSendMs: number;
}

export interface InputPacket {
  type: 'INPUT';
  seq: number;
  dt: number;
  clientTimeMs: number;
  /** Interpolated server timestamp the client was viewing when firing an attack (used for lag compensation) */
  renderServerTimeMs: number;
  moveX: number;
  moveZ: number;
  aimYaw: number;
  attack: boolean;
  dodge: boolean;
  skillSlot: -1 | 0 | 1 | 2;
  ultimate: boolean;
}

export interface SpectateTargetPacket {
  type: 'SPECTATE_TARGET';
  mode: 'free' | 'player' | 'boss';
  targetId?: string;
}

export type ClientPacket = JoinPacket | PingPacket | InputPacket | SpectateTargetPacket;

export interface PlayerSnapshot {
  id: string;
  name: string;
  heroClass: string;
  pos: Vec3;
  vel: Vec3;
  yaw: number;
  hp: number;
  maxHp: number;
  ultCharge: number;
  combo: number;
  dodging: boolean;
  lastProcessedSeq: number;
  skillCooldowns: [number, number, number];
}

export interface BossSnapshot {
  id: string;
  name: string;
  pos: Vec3;
  yaw: number;
  hp: number;
  maxHp: number;
  phase: 1 | 2;
  staggerPct: number;
  telegraphs: Array<{ id: number; x: number; z: number; radius: number; progress: number }>;
}

export interface CombatEvent {
  kind: 'hit' | 'crit' | 'perfect_dodge' | 'boss_phase' | 'armor_break' | 'boss_defeated';
  sourceId: string;
  targetId: string;
  value?: number;
  pos?: Vec3;
}

export interface WelcomePacket {
  type: 'WELCOME';
  clientId: string;
  role: ClientRole;
  roomId: string;
  tickRate: number;
  snapshotRate: number;
  serverTimeMs: number;
  serverTick: number;
}

export interface PongPacket {
  type: 'PONG';
  clientSendMs: number;
  serverRecvMs: number;
  serverSendMs: number;
  serverTick: number;
}

export interface SnapshotPacket {
  type: 'SNAPSHOT';
  tick: number;
  serverTimeMs: number;
  spectatorCount: number;
  players: PlayerSnapshot[];
  boss: BossSnapshot;
  events: CombatEvent[];
}

export interface ErrorPacket {
  type: 'ERROR';
  code: string;
  message: string;
}

export type ServerPacket = WelcomePacket | PongPacket | SnapshotPacket | ErrorPacket;
