import { LagCompensationBuffer } from './lagCompensation';
import type {
  BossSnapshot,
  CombatEvent,
  InputPacket,
  PlayerSnapshot,
  SnapshotPacket,
  Vec3,
} from './protocol';

interface ServerPlayerState {
  id: string;
  name: string;
  heroClass: string;
  pos: Vec3;
  vel: Vec3;
  yaw: number;
  hp: number;
  maxHp: number;
  attackPower: number;
  moveSpeed: number;
  ultCharge: number;
  combo: number;
  lastProcessedSeq: number;
  attackCooldown: number;
  dodgeCooldown: number;
  dodgeTimer: number;
  invulnTimer: number;
  skillCooldowns: [number, number, number];
  inputQueue: InputPacket[];
}

interface BossTelegraph {
  id: number;
  x: number;
  z: number;
  radius: number;
  elapsed: number;
  duration: number;
  damage: number;
}

const ARENA_RADIUS = 21.0;

/**
 * Authoritative 60Hz Fixed-Timestep Simulation Room.
 * Validates all player inputs, computes movement/cooldowns/damage server-side,
 * runs Lag-Compensated hitbox rewinds, and drives the multi-phase Colossus Boss AI.
 */
export class AuthoritativeRoom {
  public readonly roomId: string;
  public readonly tickRate = 60;
  public readonly snapshotRate = 20;

  private tick = 0;
  private readonly startEpochMs = performance.now();
  private readonly players = new Map<string, ServerPlayerState>();
  private readonly lagBuffer = new LagCompensationBuffer(650, 450);
  private pendingEvents: CombatEvent[] = [];
  private telegraphSeq = 1;

  private boss = {
    id: 'boss_forgotten_guardian',
    name: 'THE FORGOTTEN GUARDIAN',
    pos: { x: 0, y: 0, z: -9 },
    yaw: 0,
    radius: 2.6,
    hp: 6000,
    maxHp: 6000,
    phase: 1 as 1 | 2,
    stagger: 0,
    staggerMax: 140,
    stunTimer: 0,
    attackCd: 2.0,
    telegraphs: [] as BossTelegraph[],
  };

  constructor(roomId: string) {
    this.roomId = roomId;
  }

  public getServerTimeMs(): number {
    return Math.round(performance.now() - this.startEpochMs);
  }

  public getTick(): number {
    return this.tick;
  }

  public addPlayer(id: string, name: string, heroClass: string): void {
    const speedMap: Record<string, number> = {
      hunter: 9.8,
      vanguard: 8.5,
      recon: 10.9,
      tech: 9.3,
    };
    const hpMap: Record<string, number> = {
      hunter: 1150,
      vanguard: 1580,
      recon: 980,
      tech: 1100,
    };
    const maxHp = hpMap[heroClass] ?? 1150;
    this.players.set(id, {
      id,
      name,
      heroClass,
      pos: { x: (this.players.size - 0.5) * 2.5, y: 0, z: 10 },
      vel: { x: 0, y: 0, z: 0 },
      yaw: Math.PI,
      hp: maxHp,
      maxHp,
      attackPower: 145,
      moveSpeed: speedMap[heroClass] ?? 9.5,
      ultCharge: 30,
      combo: 0,
      lastProcessedSeq: 0,
      attackCooldown: 0,
      dodgeCooldown: 0,
      dodgeTimer: 0,
      invulnTimer: 0,
      skillCooldowns: [0, 0, 0],
      inputQueue: [],
    });
  }

  public removePlayer(id: string): void {
    this.players.delete(id);
    this.lagBuffer.remove(id);
  }

  public enqueueInput(playerId: string, packet: InputPacket): void {
    const p = this.players.get(playerId);
    if (!p) return;
    if (packet.seq <= p.lastProcessedSeq) return; // drop stale/replayed inputs
    if (p.inputQueue.length > 24) p.inputQueue.shift(); // anti-flood clamp
    p.inputQueue.push(packet);
  }

  public step(dt: number): void {
    this.tick += 1;
    const nowMs = this.getServerTimeMs();

    // 1. Process authoritative player inputs (with strict anti-cheat speed/cooldown clamping)
    for (const p of this.players.values()) {
      p.attackCooldown = Math.max(0, p.attackCooldown - dt);
      p.dodgeCooldown = Math.max(0, p.dodgeCooldown - dt);
      p.invulnTimer = Math.max(0, p.invulnTimer - dt);
      for (let i = 0; i < 3; i++) p.skillCooldowns[i] = Math.max(0, p.skillCooldowns[i] - dt);

      const input = p.inputQueue.shift();
      if (input) {
        p.lastProcessedSeq = input.seq;
        // Clamp movement vector magnitude strictly <= 1.0 (anti-speedhack)
        const mag = Math.hypot(input.moveX, input.moveZ);
        const nx = mag > 1 ? input.moveX / mag : input.moveX;
        const nz = mag > 1 ? input.moveZ / mag : input.moveZ;

        const stepDt = Math.min(0.05, Math.max(0.004, input.dt || dt));
        let speedMult = 1.0;

        if (input.dodge && p.dodgeCooldown <= 0) {
          p.dodgeCooldown = 1.05;
          p.dodgeTimer = 0.22;
          p.invulnTimer = 0.36;
          this.checkPerfectDodge(p);
        }

        if (p.dodgeTimer > 0) {
          p.dodgeTimer = Math.max(0, p.dodgeTimer - stepDt);
          speedMult = 2.3;
        }

        p.vel.x = nx * p.moveSpeed * speedMult;
        p.vel.z = nz * p.moveSpeed * speedMult;
        p.pos.x += p.vel.x * stepDt;
        p.pos.z += p.vel.z * stepDt;
        p.yaw = input.aimYaw;

        // Enforce arena radius
        const distFromOrigin = Math.hypot(p.pos.x, p.pos.z);
        if (distFromOrigin > ARENA_RADIUS) {
          p.pos.x = (p.pos.x / distFromOrigin) * ARENA_RADIUS;
          p.pos.z = (p.pos.z / distFromOrigin) * ARENA_RADIUS;
        }

        // Lag-compensated attacks, skills & ultimates
        const slot = input.skillSlot;
        if (input.ultimate && p.ultCharge >= 100) {
          p.ultCharge = 0;
          this.resolveLagCompensatedHit(p, input.renderServerTimeMs, nowMs, 9.5, 6.2, 50);
        } else if ((slot === 0 || slot === 1 || slot === 2) && p.skillCooldowns[slot] <= 0) {
          const cds: [number, number, number] = [4.5, 6.5, 8.5];
          p.skillCooldowns[slot] = cds[slot];
          this.resolveLagCompensatedHit(p, input.renderServerTimeMs, nowMs, 7.5, 2.6, 25);
        } else if (input.attack && p.attackCooldown <= 0) {
          p.attackCooldown = 0.25;
          this.resolveLagCompensatedHit(p, input.renderServerTimeMs, nowMs, 4.8, 1.15, 10);
        }
      } else {
        p.vel.x *= 0.8;
        p.vel.z *= 0.8;
      }

      this.lagBuffer.record(p.id, nowMs, p.pos, 0.75);
    }

    // 2. Step authoritative Colossus Boss AI
    this.stepBoss(dt, nowMs);
  }

  private checkPerfectDodge(p: ServerPlayerState): void {
    for (const t of this.boss.telegraphs) {
      const d = Math.hypot(p.pos.x - t.x, p.pos.z - t.z);
      if (d <= t.radius + 1.1 && t.elapsed / t.duration >= 0.45) {
        p.ultCharge = Math.min(100, p.ultCharge + 18);
        this.pendingEvents.push({
          kind: 'perfect_dodge',
          sourceId: p.id,
          targetId: this.boss.id,
          pos: { ...p.pos },
        });
        break;
      }
    }
  }

  private resolveLagCompensatedHit(
    attacker: ServerPlayerState,
    renderServerTimeMs: number,
    nowMs: number,
    reach: number,
    dmgMult: number,
    staggerAmt: number
  ): void {
    if (this.boss.hp <= 0) return;

    // Rewind boss hitbox to exact timestamp attacker rendered on screen
    const rewoundBoss = this.lagBuffer.sampleAt(this.boss.id, renderServerTimeMs, nowMs);
    const bossPos = rewoundBoss ? rewoundBoss.pos : this.boss.pos;
    const bossRadius = rewoundBoss ? rewoundBoss.radius : this.boss.radius;

    const dist = Math.hypot(attacker.pos.x - bossPos.x, attacker.pos.z - bossPos.z);
    if (dist > reach + bossRadius) return;

    const isCrit = Math.random() < 0.25;
    const dmg = Math.round(attacker.attackPower * dmgMult * (isCrit ? 1.75 : 1.0));
    this.boss.hp = Math.max(0, this.boss.hp - dmg);
    attacker.combo += 1;
    attacker.ultCharge = Math.min(100, attacker.ultCharge + (isCrit ? 6 : 4));

    this.pendingEvents.push({
      kind: isCrit ? 'crit' : 'hit',
      sourceId: attacker.id,
      targetId: this.boss.id,
      value: dmg,
      pos: { ...bossPos },
    });

    this.boss.stagger += staggerAmt;
    if (this.boss.stagger >= this.boss.staggerMax) {
      this.boss.stagger = 0;
      this.boss.stunTimer = 2.4;
      this.pendingEvents.push({
        kind: 'armor_break',
        sourceId: attacker.id,
        targetId: this.boss.id,
        pos: { ...this.boss.pos },
      });
    }

    if (this.boss.phase === 1 && this.boss.hp > 0 && this.boss.hp <= this.boss.maxHp * 0.5) {
      this.boss.phase = 2;
      this.pendingEvents.push({
        kind: 'boss_phase',
        sourceId: this.boss.id,
        targetId: this.boss.id,
        value: 2,
      });
    }

    if (this.boss.hp === 0) {
      this.pendingEvents.push({
        kind: 'boss_defeated',
        sourceId: attacker.id,
        targetId: this.boss.id,
      });
    }
  }

  private stepBoss(dt: number, nowMs: number): void {
    if (this.boss.hp <= 0) {
      this.lagBuffer.record(this.boss.id, nowMs, this.boss.pos, this.boss.radius);
      return;
    }

    // Update telegraphs
    for (let i = this.boss.telegraphs.length - 1; i >= 0; i--) {
      const t = this.boss.telegraphs[i];
      t.elapsed += dt;
      if (t.elapsed >= t.duration) {
        for (const p of this.players.values()) {
          if (p.invulnTimer > 0) continue;
          if (Math.hypot(p.pos.x - t.x, p.pos.z - t.z) <= t.radius + 0.5) {
            p.hp = Math.max(0, p.hp - t.damage);
          }
        }
        this.boss.telegraphs.splice(i, 1);
      }
    }

    if (this.boss.stunTimer > 0) {
      this.boss.stunTimer -= dt;
      this.lagBuffer.record(this.boss.id, nowMs, this.boss.pos, this.boss.radius);
      return;
    }

    // Acquire nearest living player
    let target: ServerPlayerState | null = null;
    let bestD = Infinity;
    for (const p of this.players.values()) {
      if (p.hp <= 0) continue;
      const d = Math.hypot(p.pos.x - this.boss.pos.x, p.pos.z - this.boss.pos.z);
      if (d < bestD) {
        bestD = d;
        target = p;
      }
    }

    if (target) {
      const dx = target.pos.x - this.boss.pos.x;
      const dz = target.pos.z - this.boss.pos.z;
      this.boss.yaw = Math.atan2(dx, dz);
      if (bestD > 4.5) {
        const spd = this.boss.phase === 2 ? 5.2 : 4.2;
        this.boss.pos.x += (dx / bestD) * spd * dt;
        this.boss.pos.z += (dz / bestD) * spd * dt;
      }

      this.boss.attackCd -= dt;
      if (this.boss.attackCd <= 0 && bestD < 11) {
        this.boss.attackCd = this.boss.phase === 2 ? 2.1 : 3.0;
        this.boss.telegraphs.push({
          id: this.telegraphSeq++,
          x: target.pos.x,
          z: target.pos.z,
          radius: this.boss.phase === 2 ? 3.8 : 3.2,
          elapsed: 0,
          duration: 1.25,
          damage: 95,
        });
      }
    }

    this.lagBuffer.record(this.boss.id, nowMs, this.boss.pos, this.boss.radius);
  }

  public buildSnapshot(spectatorCount: number): SnapshotPacket {
    const players: PlayerSnapshot[] = Array.from(this.players.values()).map((p) => ({
      id: p.id,
      name: p.name,
      heroClass: p.heroClass,
      pos: { ...p.pos },
      vel: { ...p.vel },
      yaw: p.yaw,
      hp: p.hp,
      maxHp: p.maxHp,
      ultCharge: Math.round(p.ultCharge),
      combo: p.combo,
      dodging: p.dodgeTimer > 0,
      lastProcessedSeq: p.lastProcessedSeq,
      skillCooldowns: [...p.skillCooldowns] as [number, number, number],
    }));

    const bossSnap: BossSnapshot = {
      id: this.boss.id,
      name: this.boss.name,
      pos: { ...this.boss.pos },
      yaw: this.boss.yaw,
      hp: this.boss.hp,
      maxHp: this.boss.maxHp,
      phase: this.boss.phase,
      staggerPct: Math.min(100, Math.round((this.boss.stagger / this.boss.staggerMax) * 100)),
      telegraphs: this.boss.telegraphs.map((t) => ({
        id: t.id,
        x: t.x,
        z: t.z,
        radius: t.radius,
        progress: Math.min(1, t.elapsed / t.duration),
      })),
    };

    const events = this.pendingEvents;
    this.pendingEvents = [];

    return {
      type: 'SNAPSHOT',
      tick: this.tick,
      serverTimeMs: this.getServerTimeMs(),
      spectatorCount,
      players,
      boss: bossSnap,
      events,
    };
  }
}
