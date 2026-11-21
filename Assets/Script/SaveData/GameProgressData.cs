using System;
using MessagePack;

namespace Base
{
    [Serializable]
    [MessagePackObject]
    public partial class GameProgressData
    {
        [Key(0)] public string SceneName;
        [Key(1)] public string CheckpointId;
        [Key(2)] public int PlayedSeconds;
        [Key(3)] public long LastPlayedUnixSeconds;
    }
}
