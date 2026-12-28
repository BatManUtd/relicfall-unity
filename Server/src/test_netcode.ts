import assert from 'node:assert/strict';
import WebSocket from 'ws';
import type { ServerPacket, SnapshotPacket, WelcomePacket } from './protocol';
import { RelicfallGameServer } from './server';

function connectClient(url: string): Promise<{ ws: WebSocket; messages: ServerPacket[] }> {
  return new Promise((resolve, reject) => {
    const ws = new WebSocket(url);
    const messages: ServerPacket[] = [];
    ws.on('message', (raw) => messages.push(JSON.parse(raw.toString())));
    ws.on('open', () => resolve({ ws, messages }));
    ws.on('error', reject);
  });
}

async function waitFor<T extends ServerPacket>(
  messages: ServerPacket[],
  pred: (p: ServerPacket) => p is T,
  timeoutMs = 2000
): Promise<T> {
  const start = Date.now();
  while (Date.now() - start < timeoutMs) {
    const found = messages.find(pred);
    if (found) return found;
    await new Promise((r) => setTimeout(r, 15));
  }
  throw new Error('Timed out waiting for expected server packet');
}

async function runTests(): Promise<void> {
  const server = new RelicfallGameServer(0);
  const port = server.getAddressPort();
  const url = `ws://127.0.0.1:${port}`;

  try {
    // 1. Player Join + Clock Sync
    const player = await connectClient(url);
    player.ws.send(JSON.stringify({ type: 'JOIN', name: 'VANCE', heroClass: 'hunter', role: 'player', roomId: 'test_room' }));
    const welcome = await waitFor(player.messages, (p): p is WelcomePacket => p.type === 'WELCOME');
    assert.equal(welcome.role, 'player');
    assert.equal(welcome.tickRate, 60);

    const t0 = Date.now();
    player.ws.send(JSON.stringify({ type: 'PING', clientSendMs: t0 }));
    const pong = await waitFor(player.messages, (p): p is Extract<ServerPacket, { type: 'PONG' }> => p.type === 'PONG');
    assert.equal(pong.clientSendMs, t0);
    assert.ok(pong.serverSendMs >= pong.serverRecvMs);

    // 2. Spectator Join + Read-Only Enforcement
    const spectator = await connectClient(url);
    spectator.ws.send(JSON.stringify({ type: 'JOIN', name: 'OBSERVER_1', heroClass: 'recon', role: 'spectator', roomId: 'test_room' }));
    const specWelcome = await waitFor(spectator.messages, (p): p is WelcomePacket => p.type === 'WELCOME');
    assert.equal(specWelcome.role, 'spectator');

    spectator.ws.send(JSON.stringify({
      type: 'INPUT', seq: 1, dt: 0.016, clientTimeMs: 0, renderServerTimeMs: 0,
      moveX: 1, moveZ: 0, aimYaw: 0, attack: true, dodge: false, skillSlot: -1, ultimate: false,
    }));
    const specErr = await waitFor(spectator.messages, (p): p is Extract<ServerPacket, { type: 'ERROR' }> => p.type === 'ERROR');
    assert.equal(specErr.code, 'SPECTATOR_READONLY');

    // 3. Client-Side Prediction Reconciliation + Lag-Compensated Boss Attack
    for (let seq = 1; seq <= 25; seq++) {
      player.ws.send(JSON.stringify({
        type: 'INPUT',
        seq,
        dt: 0.05,
        clientTimeMs: Date.now(),
        renderServerTimeMs: welcome.serverTimeMs + seq * 16,
        moveX: 0,
        moveZ: -1, // move straight toward boss at z=-9
        aimYaw: Math.PI,
        attack: seq >= 18,
        dodge: false,
        skillSlot: seq === 22 ? 0 : -1,
        ultimate: false,
      }));
    }

    // Wait for spectator to receive authoritative snapshot showing processed seq & boss damage
    const snap = await waitFor(
      spectator.messages,
      (p): p is SnapshotPacket =>
        p.type === 'SNAPSHOT' &&
        p.players.length === 1 &&
        p.players[0].lastProcessedSeq >= 20 &&
        p.boss.hp < p.boss.maxHp,
      3000
    );

    assert.equal(snap.spectatorCount, 1);
    assert.ok(snap.players[0].pos.z < 10, 'Player moved authoritatively toward boss');
    assert.ok(snap.boss.hp < snap.boss.maxHp, 'Lag-compensated attack damaged authoritative boss');

    console.log('ALL AUTHORITATIVE NETCODE TESTS PASSED:', {
      processedSeq: snap.players[0].lastProcessedSeq,
      playerPosZ: Number(snap.players[0].pos.z.toFixed(2)),
      bossHp: `${snap.boss.hp}/${snap.boss.maxHp}`,
      spectatorCount: snap.spectatorCount,
    });

    player.ws.close();
    spectator.ws.close();
  } finally {
    await server.close();
  }
}

runTests().catch((err) => {
  console.error(err);
  process.exit(1);
});
