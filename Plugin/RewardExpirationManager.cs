using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Serialization;
using Rocket.API;
using Rocket.Core;
using Rocket.Unturned.Chat;
using Rocket.Unturned.Player;
using SDG.Unturned;
using Steamworks;
using Logger = Rocket.Core.Logging.Logger;

namespace Teyhota.VoteRewards.Plugin
{
    [XmlRoot("ActiveRewards")]
    public class ActiveRewardsData
    {
        [XmlElement("ActiveReward")]
        public List<ActiveReward> Rewards = new List<ActiveReward>();
    }

    public class ActiveReward
    {
        [XmlAttribute]
        public string SteamId;

        [XmlAttribute]
        public string Group;

        [XmlAttribute]
        public DateTime ExpiresAtUtc;
    }

    public class RewardExpirationManager
    {
        private static readonly XmlSerializer Serializer = new XmlSerializer(typeof(ActiveRewardsData));
        private readonly string _filePath;
        private ActiveRewardsData _data = new ActiveRewardsData();

        public RewardExpirationManager(string pluginDirectory)
        {
            _filePath = Path.Combine(pluginDirectory, "ActiveRewards.xml");
        }

        public void Load()
        {
            if (!File.Exists(_filePath))
            {
                _data = new ActiveRewardsData();
                return;
            }

            try
            {
                using (var stream = new FileStream(_filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    _data = (ActiveRewardsData)Serializer.Deserialize(stream) ?? new ActiveRewardsData();
                }
            }
            catch (Exception ex)
            {
                Logger.LogError($"VoteRewards >> Failed to load ActiveRewards.xml: {ex.Message}");
                _data = new ActiveRewardsData();
            }
        }

        public void Save()
        {
            try
            {
                string dir = Path.GetDirectoryName(_filePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string tempPath = _filePath + ".tmp";
                using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    Serializer.Serialize(stream, _data);
                }

                if (File.Exists(_filePath))
                {
                    File.Delete(_filePath);
                }
                File.Move(tempPath, _filePath);
            }
            catch (Exception ex)
            {
                Logger.LogError($"VoteRewards >> Failed to save ActiveRewards.xml: {ex.Message}");
            }
        }

        public bool HasActiveReward(string steamId, string group)
        {
            if (string.IsNullOrEmpty(steamId) || string.IsNullOrEmpty(group))
            {
                return false;
            }

            DateTime now = DateTime.UtcNow;
            return _data.Rewards.Any(r =>
                string.Equals(r.SteamId, steamId, StringComparison.Ordinal) &&
                string.Equals(r.Group, group, StringComparison.OrdinalIgnoreCase) &&
                r.ExpiresAtUtc > now);
        }

        public void TrackReward(string steamId, string group, double expirationHours)
        {
            if (expirationHours <= 0 || string.IsNullOrEmpty(steamId) || string.IsNullOrEmpty(group))
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            var existing = _data.Rewards.FirstOrDefault(r =>
                string.Equals(r.SteamId, steamId, StringComparison.Ordinal) &&
                string.Equals(r.Group, group, StringComparison.OrdinalIgnoreCase));

            if (existing != null)
            {
                DateTime baseTime = existing.ExpiresAtUtc > now ? existing.ExpiresAtUtc : now;
                existing.ExpiresAtUtc = baseTime.AddHours(expirationHours);
            }
            else
            {
                _data.Rewards.Add(new ActiveReward
                {
                    SteamId = steamId,
                    Group = group,
                    ExpiresAtUtc = now.AddHours(expirationHours)
                });
            }

            Save();
        }

        public void ProcessExpirations()
        {
            if (_data.Rewards.Count == 0)
            {
                return;
            }

            DateTime now = DateTime.UtcNow;
            bool changed = false;

            for (int i = _data.Rewards.Count - 1; i >= 0; i--)
            {
                ActiveReward entry = _data.Rewards[i];
                if (entry.ExpiresAtUtc > now)
                {
                    continue;
                }

                R.Permissions.RemovePlayerFromGroup(entry.Group, new RocketPlayer(entry.SteamId));
                _data.Rewards.RemoveAt(i);
                changed = true;

                if (ulong.TryParse(entry.SteamId, out ulong steamId64) &&
                    Provider.clients.Any(c => c.playerID.steamID.m_SteamID == steamId64))
                {
                    UnturnedPlayer onlinePlayer = UnturnedPlayer.FromCSteamID(new CSteamID(steamId64));
                    if (onlinePlayer != null && VoteRewardsPlugin.Instance != null)
                    {
                        UnturnedChat.Say(onlinePlayer, VoteRewardsPlugin.Instance.Translate("reward_expired", entry.Group));
                    }
                }
            }

            if (changed)
            {
                Save();
            }
        }
    }
}
