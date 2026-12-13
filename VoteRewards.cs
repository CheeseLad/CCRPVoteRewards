using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using Rocket.Core;
using Rocket.Core.Utils;
using Rocket.Unturned.Chat;
using Rocket.Unturned.Player;
using SDG.Unturned;
using UnityEngine;
using Logger = Rocket.Core.Logging.Logger;

namespace Teyhota.VoteRewards
{
    public class VoteRewards
    {
        private const string ServiceDisplayName = "Unturned-Servers.net";
        private const string CheckVoteUrl = "https://unturned-servers.net/api/?object=votes&element=claim&key={0}&steamid={1}";
        private const string ClaimVoteUrl = "https://unturned-servers.net/api/?action=post&object=votes&element=claim&key={0}&steamid={1}";

        private static readonly HttpClient HttpClient = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(10)
        };
        private static readonly ConcurrentDictionary<ulong, byte> InFlightRequests = new ConcurrentDictionary<ulong, byte>();

        private static void LogErrorMainThread(string message)
        {
            TaskDispatcher.QueueOnMainThread(() => Logger.LogError(message));
        }

        public static async Task<string> GetVoteAsync(ulong steamId, string apiKey)
        {
            if (string.IsNullOrEmpty(apiKey))
            {
                LogErrorMainThread("\nVoteRewards >> UnturnedServersApiKey not found\n");
                return null;
            }

            string result;
            try
            {
                result = await HttpClient.GetStringAsync(string.Format(CheckVoteUrl, apiKey, steamId)).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                LogErrorMainThread($"\nVoteRewards >> Could not connect to {ServiceDisplayName}'s API\n");
                return null;
            }

            result = result?.Trim() ?? string.Empty;

            if (result.Length != 1)
            {
                if (result == "Error: invalid server key" || result == "Error: server key not found")
                {
                    LogErrorMainThread($"\nVoteRewards >> API key is invalid ({result})\n");
                }
                else if (result == "Error: no server key")
                {
                    LogErrorMainThread("\nVoteRewards >> API key not found\n");
                }
                else
                {
                    LogErrorMainThread($"\nVoteRewards >> Unexpected response from {ServiceDisplayName}'s API: {result}\n");
                }

                return null;
            }

            return result;
        }

        public static async Task<bool> SetVoteAsync(ulong steamId, string apiKey)
        {
            if (string.IsNullOrEmpty(apiKey))
            {
                return false;
            }

            string result;
            try
            {
                result = await HttpClient.GetStringAsync(string.Format(ClaimVoteUrl, apiKey, steamId)).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                LogErrorMainThread($"\nVoteRewards >> Could not connect to {ServiceDisplayName}'s API\n");
                return false;
            }

            result = result?.Trim() ?? string.Empty;

            if (result.Length != 1)
            {
                LogErrorMainThread($"\nVoteRewards >> Unexpected response from {ServiceDisplayName}'s API while claiming vote: {result}\n");
                return false;
            }

            return result == "1";
        }

        public static void HandleVote(UnturnedPlayer player, bool giveReward)
        {
            string apiKey = Plugin.VoteRewardsPlugin.Instance.Configuration.Instance.UnturnedServersApiKey;
            if (string.IsNullOrEmpty(apiKey))
            {
                if (giveReward)
                {
                    UnturnedChat.Say(player, Plugin.VoteRewardsPlugin.Instance.Translate("failed_to_connect"), Color.red);
                }
                return;
            }

            ulong steamId = player.CSteamID.m_SteamID;
            if (!InFlightRequests.TryAdd(steamId, 0))
            {
                return;
            }

            Task.Run(async () =>
            {
                try
                {
                    string voteResult = await GetVoteAsync(steamId, apiKey).ConfigureAwait(false);

                    bool claimed = false;
                    if (voteResult == "1" && giveReward)
                    {
                        claimed = await SetVoteAsync(steamId, apiKey).ConfigureAwait(false);
                    }

                    TaskDispatcher.QueueOnMainThread(() =>
                    {
                        if (Plugin.VoteRewardsPlugin.Instance == null)
                        {
                            return;
                        }

                        if (!Provider.clients.Any(c => c.playerID.steamID.m_SteamID == steamId))
                        {
                            return;
                        }

                        if (voteResult == null && giveReward)
                        {
                            UnturnedChat.Say(player, Plugin.VoteRewardsPlugin.Instance.Translate("failed_to_connect"), Color.red);
                        }
                        else if (voteResult == "0") // Has not voted
                        {
                            UnturnedChat.Say(player, Plugin.VoteRewardsPlugin.Instance.Translate("not_yet_voted", ServiceDisplayName), Color.red);
                        }
                        else if (voteResult == "1") // Has voted & not claimed
                        {
                            if (giveReward)
                            {
                                if (claimed)
                                {
                                    GiveReward(player);
                                }
                                else
                                {
                                    UnturnedChat.Say(player, Plugin.VoteRewardsPlugin.Instance.Translate("failed_to_connect"), Color.red);
                                }
                            }
                            else
                            {
                                UnturnedChat.Say(player, Plugin.VoteRewardsPlugin.Instance.Translate("pending_reward"));
                            }
                        }
                        else if (voteResult == "2") // Has voted & claimed
                        {
                            if (giveReward)
                            {
                                UnturnedChat.Say(player, Plugin.VoteRewardsPlugin.Instance.Translate("already_voted"), Color.red);
                            }
                        }
                    });
                }
                finally
                {
                    InFlightRequests.TryRemove(steamId, out _);
                }
            });
        }

        public static void GiveReward(UnturnedPlayer player)
        {
            string group = Plugin.VoteRewardsPlugin.Instance.Configuration.Instance.RewardGroup;
            if (string.IsNullOrEmpty(group))
            {
                UnturnedChat.Say(player, "The admin hasn't setup rewards yet.", Color.red);
                return;
            }

            R.Permissions.AddPlayerToGroup(group, player);
            Plugin.VoteRewardsPlugin.Instance.ExpirationManager?.TrackReward(
                player.Id,
                group,
                Plugin.VoteRewardsPlugin.Instance.Configuration.Instance.GroupExpirationHours
            );

            UnturnedChat.Say(player, Plugin.VoteRewardsPlugin.Instance.Translate("reward", group + " Permission Group"));

            // Optional global announcement
            if (Plugin.VoteRewardsPlugin.Instance.Configuration.Instance.GlobalAnnouncement)
            {
                string announcement = Plugin.VoteRewardsPlugin.Instance.Translate("reward_announcement", player.CharacterName, group);
                foreach (SteamPlayer sP in Provider.clients)
                {
                    if (sP.playerID.steamID != player.CSteamID)
                    {
                        ChatManager.serverSendMessage(announcement, Color.green, null, sP, EChatMode.GLOBAL, null, true);
                    }
                }
            }
        }
    }
}
