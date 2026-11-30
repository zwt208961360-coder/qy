using System.Collections.Generic;
using Qingyun.Net.Wire;

namespace Qingyun.Net
{
    /// <summary>
    /// Extra hooks for the 「云海正邪 3v3」 room mode (NetGameMode.Arena3v3). Implement this in addition to
    /// INetGameBridge; NetGameDirector detects it with an "as" cast. Without it 3v3 matches cannot start.
    /// All fighters (human or AI) are spawned through ServerSpawnFighter; the base ServerSpawnPlayer is NOT called.
    /// </summary>
    public interface INetTeamGameBridge : INetGameBridge
    {
        /// <summary>
        /// Both sides, right after OnModeStart: room options (map, respawn, friendly fire, sense limit, round time...)
        /// and the full fighter list (humans + AI) with effective loadouts. On guests ActorId is already filled.
        /// </summary>
        void OnTeamMatchStart(RoomState room, List<PlannedActor> fighters);

        /// <summary>
        /// Host: spawn one fighter. p.Team 0 = 正道/青云门 (web team 'p'), 1 = 邪道/雾都 ('e'); p.Index = spawn slot inside the team
        /// (use room.Options.FriendlySpawn to keep a team together); p.Loadout = realm/stage + 法宝 + 功法 (same field names as Core Loadout);
        /// AI only (p.IsAi): p.Skill -> Core ai.skill, p.Sense -> AI 神识, p.Nick = display name. Humans: p.ClientId is the owner.
        /// p.Sense/SenseAllowed also tell whether the 神识 key (G) is allowed for humans (room option 神识限制).
        /// Return the actor id used in snapshots (0..65534).
        /// </summary>
        int ServerSpawnFighter(PlannedActor p);

        /// <summary>Host, polled every 0.25 s: alive/out-of-play and hp fraction of every fighter. See TeamActorStatus.</summary>
        void ServerQueryTeamStatus(TeamStatus into);

        /// <summary>Host, once when the match ends: fill ResultRow.Team/Seat/Kills/Deaths/Damage/PerfectDefs/HpFrac (Nick/IsAi/RttMs are completed by Net).</summary>
        void ServerCollectResults(MatchResultMsg into);

        /// <summary>Both sides: show the results table (and stop gameplay input). Then the host can call BackToRoom / Rematch.</summary>
        void OnMatchResult(MatchResultMsg result);

        /// <summary>
        /// Local player died and cannot respawn right now: follow ally actorId in third person (-1 = stop spectating,
        /// e.g. after a respawn). Net calls it again with the next living ally when the target dies or the player presses next/prev.
        /// </summary>
        void ClientSpectate(int actorId);
    }
}
