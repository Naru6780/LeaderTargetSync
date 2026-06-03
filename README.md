# Leader Target Sync

A tiny Dalamud plugin that mirrors a configured party leader's target onto this character.

It is intended for follower clients: when the leader targets a valid battle target, the follower targets the same object. When the leader has no valid battle target, the follower clears its target.

## Commands

```text
/ltsync leader Artemis Potato
/ltsync on
/ltsync status
```

Useful options:

```text
/ltsync off
/ltsync slot 1
/ltsync clear on
/ltsync battleonly on
/ltsync dead on
/ltsync interval 100
```

## Dalamud Repository

Add this custom plugin repository:

```text
https://raw.githubusercontent.com/Naru6780/LeaderTargetSync/main/pluginmaster.json
```
