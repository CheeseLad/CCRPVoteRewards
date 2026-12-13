using System;
using System.Collections;
using System.Linq;
using Rocket.API.Collections;
using Rocket.Core.Plugins;
using Rocket.Unturned;
using Rocket.Unturned.Player;
using SDG.Unturned;
using Steamworks;
using UnityEngine;
using Logger = Rocket.Core.Logging.Logger;

namespace Teyhota.VoteRewards.Plugin
{
    public class VoteRewardsPlugin : RocketPlugin<VoteRewardsConfig>
    {
        public static string PluginName = "VoteRewards";
        public static string PluginVersion = "3.0.2";
        public static VoteRewardsPlugin Instance;
        public RewardExpirationManager ExpirationManager { get; private set; }

        public static void Write(string message)
        {
            Console.ForegroundColor = ConsoleColor.White;
            Console.WriteLine(message);
            Console.ResetColor();
        }

        public static void Write(string message, ConsoleColor color)
        {
            Console.ForegroundColor = color;
            Console.WriteLine(message);
            Console.ResetColor();
        }

        protected override void Load()
        {
            Instance = this;
            ExpirationManager = new RewardExpirationManager(Directory);
            ExpirationManager.Load();
            ExpirationManager.ProcessExpirations();
            InvokeRepeating(nameof(CheckExpiredRewards), 60f, 60f);

            U.Events.OnPlayerConnected += OnPlayerConnected;

            Write("\n" + PluginName + " " + PluginVersion, ConsoleColor.Cyan);
            Write("Made by Teyhota\n", ConsoleColor.Cyan);

            if (string.IsNullOrEmpty(Configuration.Instance.RewardGroup))
            {
                Logger.LogError("VoteRewards >> No reward group configured\n");
            }

            if (string.IsNullOrEmpty(Configuration.Instance.UnturnedServersApiKey))
            {
                Logger.LogError("VoteRewards >> UnturnedServersApiKey not found\n");
            }
        }

        public void OnPlayerConnected(UnturnedPlayer player)
        {
            if (!Configuration.Instance.AlertOnJoin)
            {
                return;
            }

            if (ExpirationManager != null && ExpirationManager.HasActiveReward(player.Id, Configuration.Instance.RewardGroup))
            {
                return;
            }

            float delay = Configuration.Instance.AlertOnJoinDelaySeconds;
            if (delay > 0f)
            {
                StartCoroutine(DelayedJoinAlert(player, delay));
            }
            else
            {
                VoteRewards.HandleVote(player, false);
            }
        }

        private IEnumerator DelayedJoinAlert(UnturnedPlayer player, float delaySeconds)
        {
            CSteamID steamId = player.CSteamID;
            string playerId = player.Id;

            yield return new WaitForSeconds(delaySeconds);

            if (Instance == null || !Provider.clients.Any(c => c.playerID.steamID == steamId))
            {
                yield break;
            }

            if (ExpirationManager != null && ExpirationManager.HasActiveReward(playerId, Configuration.Instance.RewardGroup))
            {
                yield break;
            }

            VoteRewards.HandleVote(player, false);
        }

        private void CheckExpiredRewards()
        {
            ExpirationManager?.ProcessExpirations();
        }

        protected override void Unload()
        {
            StopAllCoroutines();
            CancelInvoke(nameof(CheckExpiredRewards));
            U.Events.OnPlayerConnected -= OnPlayerConnected;
            Instance = null;
        }

        public override TranslationList DefaultTranslations
        {
            get
            {
                return new TranslationList()
                {
                    {"already_voted", "You have already voted in the last 24 hours."},
                    {"not_yet_voted", "You have not yet voted for this server on {0}. Type /vote"},
                    {"pending_reward", "You have a pending reward for your vote! Type /reward"},
                    {"free_reward", "You gave {0} a free reward!"},
                    {"reward", "You've been rewarded {0}. Thanks for voting!"},
                    {"reward_expired", "Your {0} vote reward has expired! Type /vote and then /reward to renew it."},
                    {"reward_announcement", "{0} voted and received the {1} rank! Type /vote then /reward to get yours!"},
                    {"failed_to_connect", "Failed to connect, please try again later..."}
                };
            }
        }
    }
}
