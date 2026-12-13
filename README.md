# VoteRewards for Unturned 3.0 (CCRP)

Receive rewards for voting on Unturned-Servers.net<br>
Rewards grant Permission groups<br>
Easy to configure

### Commands:
/reward - Claim reward after voting for server<br>
/reward &lt;player&gt; - Force-give a reward to a player if you have corresponding permission

### Permissions:
voterewards.reward<br>
voterewards.givereward

### Services:
Unturned-Servers.net

### Rewards:
Grants the permission group configured in `RewardGroup` (default: `Voter`).<br>
Group rewards expire after `GroupExpirationHours` (default: 24 hours; set to `0` for permanent) and are persisted in `ActiveRewards.xml`.
