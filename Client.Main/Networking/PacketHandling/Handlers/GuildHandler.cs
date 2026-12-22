using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Client.Main.Controls.UI;
using Client.Main.Core.Client;
using Client.Main.Core.Utilities;
using Client.Main.Models;
using Client.Main.Networking.Services;
using Client.Main.Scenes;
using Microsoft.Extensions.Logging;
using MUnique.OpenMU.Network.Packets.ServerToClient;

namespace Client.Main.Networking.PacketHandling.Handlers
{
    /// <summary>
    /// Handles guild packets: guild assignment of players in scope, guild cache, member list,
    /// creation flow and kick/leave results. Mirrors WSclient.cpp ReceiveGuild* (l.7036-7600).
    /// </summary>
    public class GuildHandler : IGamePacketHandler
    {
        private readonly ILogger<GuildHandler> _logger;
        private readonly CharacterState _characterState;
        private readonly CharacterService _characterService;
        private readonly NetworkManager _networkManager;

        public GuildHandler(ILoggerFactory loggerFactory, CharacterState characterState, CharacterService characterService, NetworkManager networkManager)
        {
            _logger = loggerFactory.CreateLogger<GuildHandler>();
            _characterState = characterState;
            _characterService = characterService;
            _networkManager = networkManager;
        }

        private GuildManager Guilds => _networkManager.GetGuildManager();

        /// <summary>AssignCharacterToGuild (0x65): players in scope that belong to a guild.</summary>
        [PacketHandler(0x65, PacketRouter.NoSubCode)]
        public Task HandleAssignCharacterToGuildAsync(Memory<byte> packet)
        {
            try
            {
                var assign = new AssignCharacterToGuild(packet);
                int count = assign.PlayerCount;
                while (count > 0 && AssignCharacterToGuild.GetRequiredSize(count) > packet.Length)
                    count--;
                for (int i = 0; i < count; i++)
                {
                    var relation = assign[i];
                    ushort playerId = (ushort)(relation.PlayerId & 0x7FFF);
                    bool isSelf = playerId == _characterState.Id;
                    Guilds.AssignPlayer(playerId, relation.GuildId, relation.Role, isSelf);
                    _logger.LogDebug("Player {Player:X4} in guild {GuildId} as {Role}{Self}.",
                        playerId, relation.GuildId, relation.Role, isSelf ? " (self)" : string.Empty);

                    if (Guilds.ShouldRequestGuild(relation.GuildId))
                        _ = _characterService.SendGuildInfoRequestAsync(relation.GuildId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing AssignCharacterToGuild (0x65).");
            }

            return Task.CompletedTask;
        }

        /// <summary>GuildMemberLeftGuild (0x5D): a player (maybe the hero) is no longer a guild member.</summary>
        [PacketHandler(0x5D, PacketRouter.NoSubCode)]
        public Task HandleGuildMemberLeftGuildAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < GuildMemberLeftGuild.Length)
                {
                    _logger.LogWarning("GuildMemberLeftGuild packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var left = new GuildMemberLeftGuild(packet);
                ushort playerId = (ushort)(left.PlayerId & 0x7FFF);
                bool isSelf = playerId == _characterState.Id;
                string guildName = isSelf ? Guilds.OwnGuild?.Name ?? string.Empty : string.Empty;
                bool wasOwnMember = !isSelf && Guilds.HasGuild && Guilds.GetPlayerGuildId(playerId) == Guilds.OwnGuildId;
                Guilds.RemovePlayer(playerId, isSelf);
                // The guild master gets no kick result from OpenMU; refresh the member list instead.
                if (wasOwnMember)
                    _ = _characterService.SendGuildListRequestAsync();
                _logger.LogDebug("Player {Id:X4} left the guild (GM: {IsGM}).", playerId, left.IsGuildMaster);

                if (isSelf)
                {
                    ShowSystemMessage(string.IsNullOrEmpty(guildName)
                        ? UiLanguage.T("You are no longer a guild member.", "Bạn không còn là thành viên bang hội.")
                        : UiLanguage.T($"You are no longer a member of the guild {guildName}.", $"Bạn không còn là thành viên của bang hội {guildName}."));
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildMemberLeftGuild (0x5D).");
            }

            return Task.CompletedTask;
        }

        /// <summary>GuildInformation (0x66): name and mark of a guild, answer to GuildInfoRequest.</summary>
        [PacketHandler(0x66, PacketRouter.NoSubCode)]
        public Task HandleGuildInformationAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < GuildInformation.Length)
                {
                    _logger.LogWarning("GuildInformation packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var info = new GuildInformation(packet);
                Guilds.StoreGuild(new GuildInfo
                {
                    Id = info.GuildId,
                    Name = info.GuildName,
                    AllianceName = info.AllianceGuildName,
                    Type = info.GuildType,
                    Mark = GuildInfo.UnpackMark(info.Logo),
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildInformation (0x66).");
            }

            return Task.CompletedTask;
        }

        /// <summary>GuildList (0x52): members of the own guild, answer to GuildListRequest.</summary>
        [PacketHandler(0x52, PacketRouter.NoSubCode)]
        public Task HandleGuildListAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < 24)
                {
                    _logger.LogWarning("GuildList packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var list = new GuildList(packet);
                int count = list.GuildMemberCount;
                while (count > 0 && GuildList.GetRequiredSize(count) > packet.Length)
                    count--;
                var members = new List<GuildMemberInfo>(count);
                for (int i = 0; i < count; i++)
                {
                    var member = list[i];
                    members.Add(new GuildMemberInfo { Name = member.Name, Role = member.Role, ServerId = member.ServerId });
                }

                Guilds.UpdateMemberList(list.IsInGuild, list.TotalScore, list.CurrentScore, list.RivalGuildName, members);
                _logger.LogDebug("GuildList: InGuild={InGuild}, {Count} members.", list.IsInGuild, members.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildList (0x52).");
            }

            return Task.CompletedTask;
        }

        /// <summary>GuildJoinResponse (0x51): result of the own join request.</summary>
        [PacketHandler(0x51, PacketRouter.NoSubCode)]
        public Task HandleGuildJoinResponseAsync(Memory<byte> packet)
        {
            if (packet.Length < GuildJoinResponse.Length)
                return Task.CompletedTask;

            var result = new GuildJoinResponse(packet).Result;
            string text = result switch
            {
                GuildJoinResponse.GuildJoinRequestResult.Accepted => UiLanguage.T("You have joined the guild.", "Bạn đã gia nhập bang hội."),
                GuildJoinResponse.GuildJoinRequestResult.Refused => UiLanguage.T("The guild master refused your request.", "Bang chủ đã từ chối yêu cầu của bạn."),
                GuildJoinResponse.GuildJoinRequestResult.GuildFull => UiLanguage.T("The guild is full.", "Bang hội đã đầy."),
                GuildJoinResponse.GuildJoinRequestResult.Disconnected => UiLanguage.T("The guild master is not connected.", "Bang chủ không online."),
                GuildJoinResponse.GuildJoinRequestResult.NotTheGuildMaster => UiLanguage.T("That player is not a guild master.", "Người chơi đó không phải bang chủ."),
                GuildJoinResponse.GuildJoinRequestResult.AlreadyHaveGuild => UiLanguage.T("You are already in a guild.", "Bạn đã ở trong một bang hội."),
                GuildJoinResponse.GuildJoinRequestResult.GuildMasterOrRequesterIsBusy => UiLanguage.T("The guild master is busy. Try again later.", "Bang chủ đang bận. Hãy thử lại sau."),
                GuildJoinResponse.GuildJoinRequestResult.MinimumLevel6 => UiLanguage.T("You need to be at least level 6 to join a guild.", "Bạn cần đạt tối thiểu cấp 6 để gia nhập bang hội."),
                _ => UiLanguage.T($"Guild join failed ({result}).", $"Gia nhập bang hội thất bại ({result})."),
            };
            MuGame.ScheduleOnMainThread(() =>
            {
                Guilds.RaiseGuildJoinResult((byte)result);
                RequestDialog.ShowInfo(text);
            });
            return Task.CompletedTask;
        }

        /// <summary>GuildKickResponse (0x53): result of kick / leave / disband.</summary>
        [PacketHandler(0x53, PacketRouter.NoSubCode)]
        public Task HandleGuildKickResponseAsync(Memory<byte> packet)
        {
            if (packet.Length < GuildKickResponse.Length)
                return Task.CompletedTask;

            var result = new GuildKickResponse(packet).Result;
            string text = result switch
            {
                // OpenMU sends KickSucceeded to the kicked player (after 0x5D), not to the guild master.
                GuildKickResponse.GuildKickSuccess.KickSucceeded => Guilds.HasGuild
                    ? UiLanguage.T("The member has been removed from the guild.", "Thành viên đã bị loại khỏi bang hội.")
                    : UiLanguage.T("You have been removed from the guild.", "Bạn đã bị loại khỏi bang hội."),
                GuildKickResponse.GuildKickSuccess.GuildMemberWithdrawn => UiLanguage.T("You have left the guild.", "Bạn đã rời bang hội."),
                GuildKickResponse.GuildKickSuccess.GuildDisband => UiLanguage.T("The guild has been disbanded.", "Bang hội đã bị giải tán."),
                GuildKickResponse.GuildKickSuccess.FailedPasswordIncorrect => UiLanguage.T("Incorrect security code.", "Mã bảo mật không đúng."),
                GuildKickResponse.GuildKickSuccess.KickFailedBecausePlayerIsNotGuildMaster => UiLanguage.T("Only the guild master can do that.", "Chỉ bang chủ mới làm được điều đó."),
                _ => UiLanguage.T("The request failed.", "Yêu cầu thất bại."),
            };

            if (result == GuildKickResponse.GuildKickSuccess.KickSucceeded && Guilds.HasGuild)
                _ = _characterService.SendGuildListRequestAsync();

            // Leaving or disbanding ends the own membership right away, as ReceiveGuildResult in the original client.
            // OpenMU also does not send GuildMemberLeftGuild (0x5D) to the members of a disbanded guild
            // (GameServer.GuildDeletedAsync removes the guild before iterating its players).
            if (result is GuildKickResponse.GuildKickSuccess.GuildDisband or GuildKickResponse.GuildKickSuccess.GuildMemberWithdrawn)
                Guilds.RemovePlayer(_characterState.Id, isSelf: true);

            MuGame.ScheduleOnMainThread(() =>
            {
                Guilds.RaiseGuildKickResult((byte)result);
                RequestDialog.ShowInfo(text);
            });
            return Task.CompletedTask;
        }

        /// <summary>ShowGuildMasterDialog (0x54): talking to the guild master NPC.</summary>
        [PacketHandler(0x54, PacketRouter.NoSubCode)]
        public Task HandleShowGuildMasterDialogAsync(Memory<byte> packet)
        {
            MuGame.ScheduleOnMainThread(Guilds.RaiseGuildMasterDialog);
            return Task.CompletedTask;
        }

        /// <summary>ShowGuildCreationDialog (0x55): open the guild creation window.</summary>
        [PacketHandler(0x55, PacketRouter.NoSubCode)]
        public Task HandleShowGuildCreationDialogAsync(Memory<byte> packet)
        {
            MuGame.ScheduleOnMainThread(Guilds.RaiseGuildCreationDialog);
            return Task.CompletedTask;
        }

        /// <summary>GuildCreationResult (0x56).</summary>
        [PacketHandler(0x56, PacketRouter.NoSubCode)]
        public Task HandleGuildCreationResultAsync(Memory<byte> packet)
        {
            if (packet.Length < GuildCreationResult.Length)
                return Task.CompletedTask;

            var result = new GuildCreationResult(packet);
            bool success = result.Success;
            var error = result.Error;
            MuGame.ScheduleOnMainThread(() =>
            {
                Guilds.RaiseGuildCreationResult(success, (byte)error);
                (MuGame.Instance?.ActiveScene as GameScene)?.GuildCreate?.OnCreationResult(success);
                RequestDialog.ShowInfo(success
                    ? UiLanguage.T("Your guild has been created.", "Bang hội của bạn đã được tạo.")
                    : error == GuildCreationResult.GuildCreationErrorType.GuildNameAlreadyTaken
                        ? UiLanguage.T("This guild name is already taken.", "Tên bang hội này đã được dùng.")
                        : UiLanguage.T("The guild could not be created.", "Không thể tạo bang hội."));
            });
            return Task.CompletedTask;
        }

        // ─────────────────────────── Guild war / battle soccer ───────────────────────────

        /// <summary>GuildWarRequestResult (0x60): result of the own /war or /battlesoccer request.</summary>
        [PacketHandler(0x60, PacketRouter.NoSubCode)]
        public Task HandleGuildWarRequestResultAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < GuildWarRequestResult.Length)
                {
                    _logger.LogWarning("GuildWarRequestResult packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var result = new GuildWarRequestResult(packet).Result;
                ShowSystemMessage(result switch
                {
                    GuildWarRequestResult.RequestResult.GuildNotFound => UiLanguage.T("That guild does not exist.", "Bang hội đó không tồn tại."),
                    GuildWarRequestResult.RequestResult.RequestSentToGuildMaster => UiLanguage.T("The request has been sent. Waiting for the guild master's answer.", "Đã gửi yêu cầu. Đang chờ bang chủ trả lời."),
                    GuildWarRequestResult.RequestResult.GuildMasterOffline => UiLanguage.T("The guild master of that guild is not connected.", "Bang chủ của bang hội đó không online."),
                    GuildWarRequestResult.RequestResult.NotInGuild => UiLanguage.T("You are not in a guild.", "Bạn không ở trong bang hội nào."),
                    GuildWarRequestResult.RequestResult.NotTheGuildMaster => UiLanguage.T("Only the guild master can declare a guild war.", "Chỉ bang chủ mới có thể tuyên chiến bang hội."),
                    GuildWarRequestResult.RequestResult.AlreadyInWar => UiLanguage.T("That guild is already at war.", "Bang hội đó đang trong chiến tranh."),
                    _ => UiLanguage.T("The guild war could not be started.", "Không thể bắt đầu chiến tranh bang hội."),
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildWarRequestResult (0x60).");
            }

            return Task.CompletedTask;
        }

        /// <summary>GuildWarRequest (0x61): another guild master asks the own guild master for a war or battle soccer.</summary>
        [PacketHandler(0x61, PacketRouter.NoSubCode)]
        public Task HandleGuildWarRequestAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < GuildWarRequest.Length)
                {
                    _logger.LogWarning("GuildWarRequest packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var request = new GuildWarRequest(packet);
                string guildName = request.GuildName;
                var type = request.Type;
                Guilds.PendingWarRequestGuild = guildName;
                Guilds.PendingWarRequestType = type;

                void Answer(bool accepted)
                {
                    Guilds.PendingWarRequestGuild = string.Empty;
                    _ = _characterService.SendGuildWarResponseAsync(accepted);
                }

                MuGame.ScheduleOnMainThread(() => RequestDialog.Show(
                    type == GuildWarType.Soccer
                        ? UiLanguage.T($"The guild {guildName} challenges your guild to a battle soccer match.", $"Bang hội {guildName} thách đấu bang hội của bạn một trận Battle Soccer.")
                        : UiLanguage.T($"The guild {guildName} declares war on your guild.", $"Bang hội {guildName} tuyên chiến với bang hội của bạn."),
                    onAccept: () => Answer(true),
                    onReject: () => Answer(false)));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildWarRequest (0x61).");
            }

            return Task.CompletedTask;
        }

        /// <summary>GuildWarDeclared (0x62): the war started, sent to all members of both guilds.</summary>
        [PacketHandler(0x62, PacketRouter.NoSubCode)]
        public Task HandleGuildWarDeclaredAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < GuildWarDeclared.Length)
                {
                    _logger.LogWarning("GuildWarDeclared packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var declared = new GuildWarDeclared(packet);
                string guildName = declared.GuildName;
                Guilds.StartWar(guildName, declared.Type, declared.TeamCode);
                ShowSystemMessage(declared.Type == GuildWarType.Soccer
                    ? UiLanguage.T($"Battle soccer against {guildName} has begun.", $"Trận Battle Soccer với {guildName} đã bắt đầu.")
                    : UiLanguage.T($"The guild war against {guildName} has begun.", $"Chiến tranh bang hội với {guildName} đã bắt đầu."));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildWarDeclared (0x62).");
            }

            return Task.CompletedTask;
        }

        /// <summary>GuildWarEnded (0x63).</summary>
        [PacketHandler(0x63, PacketRouter.NoSubCode)]
        public Task HandleGuildWarEndedAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < GuildWarEnded.Length)
                {
                    _logger.LogWarning("GuildWarEnded packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var ended = new GuildWarEnded(packet);
                string guildName = ended.GuildName;
                Guilds.EndWar();
                ShowSystemMessage(ended.Result switch
                {
                    GuildWarEnded.GuildWarResult.Won => UiLanguage.T($"Your guild won the war against {guildName}!", $"Bang hội của bạn đã thắng cuộc chiến với {guildName}!"),
                    GuildWarEnded.GuildWarResult.Lost => UiLanguage.T($"Your guild lost the war against {guildName}.", $"Bang hội của bạn đã thua cuộc chiến với {guildName}."),
                    GuildWarEnded.GuildWarResult.OtherGuildMasterCancelledWar => UiLanguage.T($"The guild master of {guildName} cancelled the war.", $"Bang chủ của {guildName} đã hủy cuộc chiến."),
                    GuildWarEnded.GuildWarResult.CancelledWar => UiLanguage.T($"The war against {guildName} was cancelled.", $"Cuộc chiến với {guildName} đã bị hủy."),
                    _ => UiLanguage.T($"The war against {guildName} has ended.", $"Cuộc chiến với {guildName} đã kết thúc."),
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildWarEnded (0x63).");
            }

            return Task.CompletedTask;
        }

        /// <summary>GuildWarScoreUpdate (0x64): sent at the start and on every score change.</summary>
        [PacketHandler(0x64, PacketRouter.NoSubCode)]
        public Task HandleGuildWarScoreUpdateAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < GuildWarScoreUpdate.Length)
                {
                    _logger.LogWarning("GuildWarScoreUpdate packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var score = new GuildWarScoreUpdate(packet);
                Guilds.UpdateWarScore(score.ScoreOfOwnGuild, score.ScoreOfEnemyGuild); // shown by GuildWarHudControl
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildWarScoreUpdate (0x64).");
            }

            return Task.CompletedTask;
        }

        /// <summary>
        /// GuildSoccerTimeUpdate (0xF3 0x22): remaining seconds, every second of a match. Parsed by hand: OpenMU sends
        /// 8 bytes with the seconds at offset 6, the 0.9.8 struct expects them at offset 4.
        /// </summary>
        [PacketHandler(0xF3, 0x22)]
        public Task HandleGuildSoccerTimeUpdateAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < 8)
                {
                    _logger.LogWarning("GuildSoccerTimeUpdate packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                int seconds = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(packet.Span[6..]);
                Guilds.SoccerRemainingSeconds = seconds; // shown by GuildWarHudControl
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildSoccerTimeUpdate (0xF3 0x22).");
            }

            return Task.CompletedTask;
        }

        /// <summary>GuildSoccerScoreUpdate (0xF3 0x23): at the start and on every goal; RedTeamGoals = 255 hides the board.</summary>
        [PacketHandler(0xF3, 0x23)]
        public Task HandleGuildSoccerScoreUpdateAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < GuildSoccerScoreUpdate.Length)
                {
                    _logger.LogWarning("GuildSoccerScoreUpdate packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var score = new GuildSoccerScoreUpdate(packet);
                Guilds.UpdateSoccerScore(score.RedTeamName, score.RedTeamGoals, score.BlueTeamName, score.BlueTeamGoals); // shown by GuildWarHudControl
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildSoccerScoreUpdate (0xF3 0x23).");
            }

            return Task.CompletedTask;
        }

        // ─────────────────────────── Alliance / hostility ───────────────────────────
        // The 0.9.8 packet package has no structs for these server packets; layouts follow OpenMU ServerToClientPackets.xml.

        private const byte RelationshipAlliance = 1;
        private const byte RelationshipHostility = 2;
        private const byte RequestJoin = 1;
        private const int AllianceGuildEntrySize = 41;

        /// <summary>GuildRelationshipRequest (0xE5): another guild master asks for an alliance / hostility change.</summary>
        [PacketHandler(0xE5, PacketRouter.NoSubCode)]
        public Task HandleGuildRelationshipRequestAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < 7)
                {
                    _logger.LogWarning("GuildRelationshipRequest packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var span = packet.Span;
                byte relationship = span[3], request = span[4];
                ushort senderId = System.Buffers.Binary.BinaryPrimitives.ReadUInt16BigEndian(span[5..]);
                Guilds.PendingRelationshipRequest = (relationship, request, senderId);

                string who = _networkManager.GetScopeManager().TryGetScopeObjectName(senderId, out var name) ? name : UiLanguage.T("A guild master", "Một bang chủ");
                string guild = Guilds.GetPlayerGuildName((ushort)(senderId & 0x7FFF));
                if (guild.Length > 0)
                    who += $" ({guild})";
                string text = (relationship, request == RequestJoin) switch
                {
                    (RelationshipAlliance, true) => UiLanguage.T($"{who} wants to form an alliance with your guild.", $"{who} muốn lập liên minh với bang hội của bạn."),
                    (RelationshipAlliance, false) => UiLanguage.T($"{who} wants to leave the alliance.", $"{who} muốn rời liên minh."),
                    (RelationshipHostility, true) => UiLanguage.T($"{who} wants to declare hostility against your guild.", $"{who} muốn tuyên bố thù địch với bang hội của bạn."),
                    _ => UiLanguage.T($"{who} wants to end the hostility with your guild.", $"{who} muốn chấm dứt thù địch với bang hội của bạn."),
                };

                void Answer(bool accepted)
                {
                    Guilds.PendingRelationshipRequest = null;
                    _ = _characterService.SendGuildRelationshipChangeResponseAsync(relationship, request, accepted, senderId);
                }

                MuGame.ScheduleOnMainThread(() => RequestDialog.Show(text, onAccept: () => Answer(true), onReject: () => Answer(false)));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildRelationshipRequest (0xE5).");
            }

            return Task.CompletedTask;
        }

        /// <summary>GuildRelationshipChangeResult (0xE6): sent to requester and responder.</summary>
        [PacketHandler(0xE6, PacketRouter.NoSubCode)]
        public Task HandleGuildRelationshipChangeResultAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < 8)
                {
                    _logger.LogWarning("GuildRelationshipChangeResult packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var span = packet.Span;
                byte relationship = span[3], request = span[4], result = span[5];
                bool alliance = relationship == RelationshipAlliance, join = request == RequestJoin;
                ShowSystemMessage(result switch
                {
                    1 => (alliance, join) switch
                    {
                        (true, true) => UiLanguage.T("The guild alliance has been formed.", "Liên minh bang hội đã được lập."),
                        (true, false) => UiLanguage.T("The guild has left the alliance.", "Bang hội đã rời liên minh."),
                        (false, true) => UiLanguage.T("Hostility has been declared.", "Đã tuyên bố thù địch."),
                        _ => UiLanguage.T("The hostility has ended.", "Thù địch đã chấm dứt."),
                    },
                    16 => UiLanguage.T("The guild does not exist, or alliances are restricted during the Castle Siege.", "Bang hội không tồn tại, hoặc liên minh bị hạn chế trong thời gian Công thành."),
                    17 => UiLanguage.T("You have no authorization to do that.", "Bạn không có quyền làm điều đó."),
                    21 => UiLanguage.T("That guild is already in an alliance.", "Bang hội đó đã ở trong một liên minh."),
                    22 => UiLanguage.T("That guild is already hostile.", "Bang hội đó đã ở trạng thái thù địch."),
                    23 => UiLanguage.T("Your guild is already in an alliance.", "Bang hội của bạn đã ở trong một liên minh."),
                    24 => UiLanguage.T("Your guild already has a hostile guild.", "Bang hội của bạn đã có bang hội thù địch."),
                    25 => UiLanguage.T("The guild alliance does not exist.", "Liên minh bang hội không tồn tại."),
                    26 => UiLanguage.T("The hostile guild does not exist.", "Bang hội thù địch không tồn tại."),
                    27 => UiLanguage.T("Only the alliance master can do that.", "Chỉ minh chủ liên minh mới làm được điều đó."),
                    28 => UiLanguage.T("That guild is not a rival guild.", "Bang hội đó không phải bang hội đối địch."),
                    29 => UiLanguage.T("The requirements to create an alliance are not met.", "Chưa đủ điều kiện để lập liên minh."),
                    30 => UiLanguage.T("The alliance has reached the maximum number of guilds.", "Liên minh đã đạt số bang hội tối đa."),
                    32 => UiLanguage.T("The request has been declined.", "Yêu cầu đã bị từ chối."),
                    161 => UiLanguage.T("The alliance master is not in a Gens.", "Minh chủ liên minh không thuộc Gens nào."),
                    162 => UiLanguage.T("The guild master is not in a Gens.", "Bang chủ không thuộc Gens nào."),
                    163 => UiLanguage.T("The alliance master and guild master belong to different Gens.", "Minh chủ liên minh và bang chủ thuộc các Gens khác nhau."),
                    _ => UiLanguage.T("The guild relationship could not be changed.", "Không thể thay đổi quan hệ bang hội."),
                });

                // Alliance name (0x66) and rival guild (0x52) of the own guild changed.
                if (result == 1 && Guilds.HasGuild)
                {
                    _ = _characterService.SendGuildInfoRequestAsync(Guilds.OwnGuildId);
                    _ = _characterService.SendGuildListRequestAsync();
                    _ = _characterService.SendAllianceListRequestAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing GuildRelationshipChangeResult (0xE6).");
            }

            return Task.CompletedTask;
        }

        /// <summary>AllianceList (0xE9, C2): guilds of the own alliance, answer to RequestAllianceList.</summary>
        [PacketHandler(0xE9, PacketRouter.NoSubCode)]
        public Task HandleAllianceListAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < 8)
                {
                    _logger.LogWarning("AllianceList packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                var span = packet.Span;
                int count = Math.Min(span[4], (packet.Length - 8) / AllianceGuildEntrySize);
                var guilds = new List<AllianceGuildInfo>(count);
                for (int i = 0; i < count; i++)
                {
                    var entry = span.Slice(8 + i * AllianceGuildEntrySize, AllianceGuildEntrySize);
                    guilds.Add(new AllianceGuildInfo(ReadName(entry[33..41]), entry[0], GuildInfo.UnpackMark(entry[1..33])));
                }

                Guilds.UpdateAllianceList(guilds); // shown on the GuildInfoWindow union tab
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing AllianceList (0xE9).");
            }

            return Task.CompletedTask;
        }

        /// <summary>RemoveAllianceGuildResult (0xEB 0x01): result of kicking a guild from the alliance / leaving it.</summary>
        [PacketHandler(0xEB, 0x01)]
        public Task HandleRemoveAllianceGuildResultAsync(Memory<byte> packet)
        {
            try
            {
                if (packet.Length < 7)
                {
                    _logger.LogWarning("RemoveAllianceGuildResult packet too short: {Length}", packet.Length);
                    return Task.CompletedTask;
                }

                bool success = packet.Span[4] != 0;
                ShowSystemMessage(success ? UiLanguage.T("The guild has been removed from the alliance.", "Bang hội đã bị loại khỏi liên minh.") : UiLanguage.T("The guild could not be removed from the alliance.", "Không thể loại bang hội khỏi liên minh."));
                if (success && Guilds.HasGuild)
                {
                    _ = _characterService.SendGuildInfoRequestAsync(Guilds.OwnGuildId);
                    _ = _characterService.SendAllianceListRequestAsync();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing RemoveAllianceGuildResult (0xEB 0x01).");
            }

            return Task.CompletedTask;
        }

        private static string ReadName(ReadOnlySpan<byte> field)
        {
            int end = field.IndexOf((byte)0);
            return System.Text.Encoding.UTF8.GetString(end < 0 ? field : field[..end]);
        }

        private static void ShowSystemMessage(string text)
        {
            MuGame.ScheduleOnMainThread(() =>
                (MuGame.Instance?.ActiveScene as GameScene)?.ChatLog?.AddMessage("System", text, MessageType.Info));
        }
    }
}
