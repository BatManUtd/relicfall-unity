import { WebSocketServer, WebSocket } from 'ws';
import type { ClientPacket, ClientRole, ServerPacket } from './protocol';
import { AuthoritativeRoom } from './simulation';

interface ConnectedClient {
  id: string;
  ws: WebSocket;
  role: ClientRole;
  roomId: string;
}

export class RelicfallGameServer {
  private readonly wss: WebSocketServer;
  private readonly rooms = new Map<string, AuthoritativeRoom>();
  private readonly clients = new Map<WebSocket, ConnectedClient>();
  private clientSeq = 1;
  private tickInterval: NodeJS.Timeout | null = null;
  private snapshotCounter = 0;

  constructor(port = 8765) {
    this.wss = new WebSocketServer({ port });
    this.wss.on('connection', (ws) => this.handleConnection(ws));
    this.startLoop();
  }

  public getAddressPort(): number {
    const addr = this.wss.address();
    return typeof addr === 'object' && addr ? addr.port : 0;
  }

  private getOrCreateRoom(roomId: string): AuthoritativeRoom {
    let room = this.rooms.get(roomId);
    if (!room) {
      room = new AuthoritativeRoom(roomId);
      this.rooms.set(roomId, room);
    }
    return room;
  }

  private send(ws: WebSocket, packet: ServerPacket): void {
    if (ws.readyState === WebSocket.OPEN) {
      ws.send(JSON.stringify(packet));
    }
  }

  private handleConnection(ws: WebSocket): void {
    ws.on('message', (raw) => {
      let pkt: ClientPacket;
      try {
        pkt = JSON.parse(raw.toString()) as ClientPacket;
      } catch {
        this.send(ws, { type: 'ERROR', code: 'BAD_JSON', message: 'Invalid JSON payload' });
        return;
      }

      if (pkt.type === 'JOIN') {
        const roomId = pkt.roomId || 'frontier_sector_01';
        const room = this.getOrCreateRoom(roomId);
        const clientId = `${pkt.role === 'spectator' ? 'spec' : 'drifter'}_${this.clientSeq++}`;
        const client: ConnectedClient = { id: clientId, ws, role: pkt.role, roomId };
        this.clients.set(ws, client);

        if (pkt.role === 'player') {
          room.addPlayer(clientId, pkt.name || 'DRIFTER', pkt.heroClass || 'hunter');
        }

        this.send(ws, {
          type: 'WELCOME',
          clientId,
          role: pkt.role,
          roomId,
          tickRate: room.tickRate,
          snapshotRate: room.snapshotRate,
          serverTimeMs: room.getServerTimeMs(),
          serverTick: room.getTick(),
        });
        return;
      }

      const client = this.clients.get(ws);
      if (!client) {
        this.send(ws, { type: 'ERROR', code: 'NOT_JOINED', message: 'Send JOIN first' });
        return;
      }

      const room = this.rooms.get(client.roomId);
      if (!room) return;

      if (pkt.type === 'PING') {
        const recvMs = room.getServerTimeMs();
        this.send(ws, {
          type: 'PONG',
          clientSendMs: pkt.clientSendMs,
          serverRecvMs: recvMs,
          serverSendMs: room.getServerTimeMs(),
          serverTick: room.getTick(),
        });
      } else if (pkt.type === 'INPUT') {
        // Strict Spectator isolation — spectators have zero write authority
        if (client.role !== 'player') {
          this.send(ws, { type: 'ERROR', code: 'SPECTATOR_READONLY', message: 'Spectators cannot submit gameplay inputs' });
          return;
        }
        room.enqueueInput(client.id, pkt);
      }
    });

    ws.on('close', () => {
      const client = this.clients.get(ws);
      if (client) {
        if (client.role === 'player') {
          this.rooms.get(client.roomId)?.removePlayer(client.id);
        }
        this.clients.delete(ws);
      }
    });
  }

  private startLoop(): void {
    const fixedDt = 1 / 60;
    this.tickInterval = setInterval(() => {
      this.snapshotCounter += 1;
      const shouldBroadcast = this.snapshotCounter % 3 === 0; // 20Hz snapshot rate

      for (const [roomId, room] of this.rooms.entries()) {
        room.step(fixedDt);
        if (!shouldBroadcast) continue;

        let specCount = 0;
        const roomClients: ConnectedClient[] = [];
        for (const c of this.clients.values()) {
          if (c.roomId === roomId) {
            roomClients.push(c);
            if (c.role === 'spectator') specCount += 1;
          }
        }
        if (roomClients.length === 0) continue;

        const snapshot = room.buildSnapshot(specCount);
        const payload = JSON.stringify(snapshot);
        for (const c of roomClients) {
          if (c.ws.readyState === WebSocket.OPEN) {
            c.ws.send(payload);
          }
        }
      }
    }, 1000 / 60);
  }

  public close(): Promise<void> {
    if (this.tickInterval) clearInterval(this.tickInterval);
    return new Promise((resolve) => this.wss.close(() => resolve()));
  }
}

// Launch standalone if invoked directly
if (process.argv[1]?.endsWith('server.ts')) {
  const port = Number(process.env.PORT || 8765);
  new RelicfallGameServer(port);
  console.log(`[RELICFALL Authoritative Server] 60Hz Simulation listening on ws://0.0.0.0:${port}`);
}
