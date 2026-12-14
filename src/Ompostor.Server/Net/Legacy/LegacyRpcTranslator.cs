using Ompostor.Server.Net.Inner;
using Ompostor.Server.Net.Inner.Objects;
using Ompostor.Server.Net.Inner.Objects.Components;

namespace Ompostor.Server.Net.Legacy
{
    /// <summary>
    ///     Translates between the 2018.11.14 per-component RPC ids and the modern global
    ///     <see cref="RpcCalls" /> ids. The 2018 client numbers every component from zero.
    /// </summary>
    internal static class LegacyRpcTranslator
    {
        /// <summary>
        ///     Maps a raw 2018 RPC id, on the given object, to the server's global RpcCalls value.
        /// </summary>
        public static RpcCalls Translate(InnerNetObject obj, byte callId)
        {
            switch (obj)
            {
                case InnerPlayerControl:
                    return callId switch
                    {
                        0 => RpcCalls.PlayAnimation,
                        1 => RpcCalls.CompleteTask,
                        2 => RpcCalls.SyncSettings,
                        3 => RpcCalls.SetInfected,
                        4 => RpcCalls.Exiled,
                        5 => RpcCalls.CheckName,
                        6 => RpcCalls.SetName,
                        7 => RpcCalls.CheckColor,
                        8 => RpcCalls.SetColor,
                        9 => RpcCalls.SetHat,
                        10 => RpcCalls.ReportDeadBody,
                        11 => RpcCalls.MurderPlayer,
                        12 => RpcCalls.SendChat,
                        13 => RpcCalls.LegacyNoOp, // TimesImpostor: no server state, but must be relayed.
                        14 => RpcCalls.LegacyNoOp, // SetReady: drives the host's isReady wait, must be relayed.
                        15 => RpcCalls.StartMeeting,
                        _ => RpcCalls.LegacyNoOp,
                    };

                case InnerPlayerPhysics:
                    return callId switch
                    {
                        0 => RpcCalls.EnterVent,
                        1 => RpcCalls.ExitVent,
                        2 => RpcCalls.LegacyNoOp, // ExitAllVents
                        _ => RpcCalls.LegacyNoOp,
                    };

                case InnerCustomNetworkTransform:
                    return callId == 0 ? RpcCalls.SnapTo : RpcCalls.LegacyNoOp;

                case InnerGameData:
                    return callId switch
                    {
                        0 => RpcCalls.SetTasks,
                        1 => RpcCalls.LegacyNoOp, // GameData.CompleteTask
                        _ => RpcCalls.LegacyNoOp,
                    };

                case InnerMeetingHud:
                    return callId switch
                    {
                        0 => RpcCalls.Close,
                        1 => RpcCalls.VotingComplete,
                        2 => RpcCalls.CastVote,
                        3 => RpcCalls.ClearVote,
                        _ => RpcCalls.LegacyNoOp,
                    };

                case InnerShipStatus:
                    return callId switch
                    {
                        0 => RpcCalls.CloseDoorsOfType,
                        1 => RpcCalls.RepairSystem,
                        _ => RpcCalls.LegacyNoOp,
                    };

                default:
                    return RpcCalls.LegacyNoOp;
            }
        }

        /// <summary>
        ///     Maps a server RpcCalls value back to the 2018 id for the given object.
        /// </summary>
        public static bool TryGetLegacyId(InnerNetObject obj, RpcCalls call, out byte legacyId)
        {
            legacyId = 0;

            switch (obj)
            {
                case InnerPlayerControl:
                    switch (call)
                    {
                        case RpcCalls.PlayAnimation:
                        case RpcCalls.CompleteTask:
                        case RpcCalls.SyncSettings:
                        case RpcCalls.SetInfected:
                        case RpcCalls.Exiled:
                        case RpcCalls.CheckName:
                        case RpcCalls.SetName:
                        case RpcCalls.CheckColor:
                        case RpcCalls.SetColor:
                        case RpcCalls.SetHat:
                            legacyId = (byte)call;
                            return true;
                        case RpcCalls.ReportDeadBody:
                            legacyId = 10;
                            return true;
                        case RpcCalls.MurderPlayer:
                            legacyId = 11;
                            return true;
                        case RpcCalls.SendChat:
                            legacyId = 12;
                            return true;
                        case RpcCalls.StartMeeting:
                            legacyId = 15;
                            return true;
                    }

                    break;

                case InnerPlayerPhysics:
                    switch (call)
                    {
                        case RpcCalls.EnterVent:
                            legacyId = 0;
                            return true;
                        case RpcCalls.ExitVent:
                            legacyId = 1;
                            return true;
                    }

                    break;

                case InnerCustomNetworkTransform:
                    if (call == RpcCalls.SnapTo)
                    {
                        legacyId = 0;
                        return true;
                    }

                    break;

                case InnerGameData:
                    if (call == RpcCalls.SetTasks)
                    {
                        legacyId = 0;
                        return true;
                    }

                    break;

                case InnerMeetingHud:
                    switch (call)
                    {
                        case RpcCalls.Close:
                            legacyId = 0;
                            return true;
                        case RpcCalls.VotingComplete:
                            legacyId = 1;
                            return true;
                        case RpcCalls.CastVote:
                            legacyId = 2;
                            return true;
                        case RpcCalls.ClearVote:
                            legacyId = 3;
                            return true;
                    }

                    break;

                case InnerShipStatus:
                    switch (call)
                    {
                        case RpcCalls.CloseDoorsOfType:
                            legacyId = 0;
                            return true;
                        case RpcCalls.RepairSystem:
                            legacyId = 1;
                            return true;
                    }

                    break;
            }

            return false;
        }
    }
}
