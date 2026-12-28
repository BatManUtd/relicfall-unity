import type { Vec3 } from './protocol';

export interface EntityHistorySample {
  serverTimeMs: number;
  pos: Vec3;
  radius: number;
}

/**
 * Server-Side Lag Compensation History Buffer.
 * Records every authoritative hitbox position at 60Hz over a rolling 550ms window
 * and interpolates exact past coordinates when validating attacks from high-RTT clients.
 */
export class LagCompensationBuffer {
  private readonly maxWindowMs: number;
  private readonly maxRewindMs: number;
  private readonly history = new Map<string, EntityHistorySample[]>();

  constructor(maxWindowMs = 600, maxRewindMs = 450) {
    this.maxWindowMs = maxWindowMs;
    this.maxRewindMs = maxRewindMs;
  }

  public record(entityId: string, serverTimeMs: number, pos: Vec3, radius: number): void {
    let list = this.history.get(entityId);
    if (!list) {
      list = [];
      this.history.set(entityId, list);
    }
    list.push({ serverTimeMs, pos: { ...pos }, radius });

    const cutoff = serverTimeMs - this.maxWindowMs;
    while (list.length > 2 && list[0].serverTimeMs < cutoff) {
      list.shift();
    }
  }

  public remove(entityId: string): void {
    this.history.delete(entityId);
  }

  /**
   * Rewinds an entity's authoritative position to the exact server timestamp the attacker rendered.
   * Clamps rewind depth to `maxRewindMs` to prevent abusive artificial latency exploits.
   */
  public sampleAt(entityId: string, targetServerTimeMs: number, currentServerTimeMs: number): EntityHistorySample | null {
    const list = this.history.get(entityId);
    if (!list || list.length === 0) return null;

    const minAllowed = currentServerTimeMs - this.maxRewindMs;
    const clampedTime = Math.max(minAllowed, Math.min(currentServerTimeMs, targetServerTimeMs));

    if (clampedTime <= list[0].serverTimeMs) return list[0];
    const last = list[list.length - 1];
    if (clampedTime >= last.serverTimeMs) return last;

    for (let i = list.length - 1; i > 0; i--) {
      const b = list[i];
      const a = list[i - 1];
      if (clampedTime >= a.serverTimeMs && clampedTime <= b.serverTimeMs) {
        const span = Math.max(0.0001, b.serverTimeMs - a.serverTimeMs);
        const t = (clampedTime - a.serverTimeMs) / span;
        return {
          serverTimeMs: clampedTime,
          radius: a.radius + (b.radius - a.radius) * t,
          pos: {
            x: a.pos.x + (b.pos.x - a.pos.x) * t,
            y: a.pos.y + (b.pos.y - a.pos.y) * t,
            z: a.pos.z + (b.pos.z - a.pos.z) * t,
          },
        };
      }
    }
    return last;
  }
}
