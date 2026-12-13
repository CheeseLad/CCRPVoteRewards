using Rocket.API;

namespace Teyhota.VoteRewards.Plugin
{
    public class VoteRewardsConfig : IRocketPluginConfiguration
    {
        public static VoteRewardsConfig Instance;

        public bool AlertOnJoin = true;
        public float AlertOnJoinDelaySeconds = 8f;
        public bool GlobalAnnouncement = true;
        public string RewardGroup = "Voter";
        public double GroupExpirationHours = 24;
        public string UnturnedServersApiKey = "";

        public void LoadDefaults()
        {
            Instance = this;
            AlertOnJoin = true;
            AlertOnJoinDelaySeconds = 8f;
            GlobalAnnouncement = true;
            RewardGroup = "Voter";
            GroupExpirationHours = 24;
            UnturnedServersApiKey = "";
        }
    }
}
