using System.Collections.Generic;
using Qingyun.Net.Wire;

namespace Qingyun.Net
{
    public enum NetEndReason
    {
        Manual = 0,        // local player left
        HostEnded = 1,     // host ended the match / returned to lobby
        GameOver = 2,
        Disconnected = 3,  // connection lost (client side)
        Timeout = 4,
        Rejected = 5
    }

    public sealed class NetPlayerInfo
    {
        public ulong ClientId;
        public string Nick = "";
        public int Slot;               // 0 = host
        public int ActorId = -1;       // filled by the host after ServerSpawnPlayer
        public bool IsHost;
    }

    public sealed class NetModeStartInfo
    {
        public NetGameMode Mode;
        public uint Seed;              // shared RNG seed for deterministic cosmetics / level layout
        public bool IsHost;
        public ulong LocalClientId;
        public int LocalActorId = -1;  // on the host this is -1 inside OnModeStart (spawn happens right after)
        public readonly List<NetPlayerInfo> Players = new List<NetPlayerInfo>();

        public NetPlayerInfo FindPlayer(ulong clientId)
        {
            for (int i = 0; i < Players.Count; i++) if (Players[i].ClientId == clientId) return Players[i];
            return null;
        }
    }

    /// <summary>
    /// Implemented by the Game layer. Net never references Qingyun.Core / Qingyun.Game types.
    /// Threading: all calls happen on the Unity main thread from NetGameDirector.Update.
    /// Server side = host machine (authoritative); client side = guest machine. The host also acts as a
    /// "client" for its own local player: the director calls ClientSampleInput + ServerApplyInput for the host's player.
    /// </summary>
    public interface INetGameBridge
    {
        // ---- mode lifecycle (both sides) -------------------------------------------------------
        /// <summary>Match is starting (load scene / set up HUD). Called on host and guest.</summary>
        void OnModeStart(NetModeStartInfo info);

        /// <summary>Match ended or connection lost; tear down and return to lobby/title.</summary>
        void OnModeEnd(NetEndReason reason, string text);

        // ---- server side (host only) -----------------------------------------------------------
        /// <summary>Create the player's actor (e.g. host = 陆沉, guest = 林霜). Return the actor id used in snapshots (0..65534).</summary>
        int ServerSpawnPlayer(NetPlayerInfo player);

        /// <summary>A player left mid-match (disconnect / timeout): remove or hand the actor to AI.</summary>
        void ServerDespawnPlayer(NetPlayerInfo player, string reason);

        /// <summary>
        /// Apply a player's input to its actor for one 60 Hz tick. Held state (Move, Buttons, Yaw, Pitch, LockId)
        /// is repeated every tick; input.Actions contains one-shot actions exactly once.
        /// </summary>
        void ServerApplyInput(ulong clientId, InputFrameMsg input, float dt);

        /// <summary>Advance the authoritative simulation by dt (fixed 1/60 s).</summary>
        void ServerStep(float dt);

        /// <summary>Fill Mode/Wave/Timer/Actors/Weapons/Mists. Director sets Seq/ServerTimeMs/Ack* afterwards. Into is cleared by the director.</summary>
        void ServerFillSnapshot(SnapshotMsg into);

        /// <summary>Append one-shot events (floatText/sfx/burst/bark/banner) produced since the last call.</summary>
        void ServerDrainEvents(List<NetEvent> into);

        // ---- client side (guest; the host only uses ClientSampleInput / ClientDispatchEvents) ------
        /// <summary>
        /// Read the local player's controls (30 Hz on guests, every sim tick on the host). Fill MoveX/MoveZ/Buttons/Yaw/Pitch/LockId
        /// and append one-shot actions to input.Actions (Seq is assigned by the director). Return false to send a neutral frame.
        /// </summary>
        bool ClientSampleInput(InputFrameMsg into);

        /// <summary>Guest: run local prediction for the local actor with the latest sampled input (every rendered frame).</summary>
        void ClientPredict(InputFrameMsg latestInput, float dt);

        /// <summary>Guest: current predicted position of the local actor (recorded for reconciliation).</summary>
        bool ClientGetPredictedPosition(out NetVec3 pos);

        /// <summary>Guest: shift the local actor by delta (smooth reconciliation nudge or hard snap).</summary>
        void ClientApplyPositionCorrection(NetVec3 delta);

        /// <summary>Guest: newest raw snapshot as received (authoritative vitals of the local actor, mode/timer, HUD data).</summary>
        void ClientApplySnapshot(SnapshotMsg snapshot);

        /// <summary>Guest: render the interpolated world (other actors, weapons, mists). Called every frame once data exists.</summary>
        void ClientRender(InterpFrame frame, float dt);

        /// <summary>One-shot events to present (floating text, sfx, bursts, barks, banners). Host calls it for its own events too.</summary>
        void ClientDispatchEvents(List<NetEvent> events);
    }
}
