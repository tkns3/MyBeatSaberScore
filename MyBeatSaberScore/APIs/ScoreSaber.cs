using MyBeatSaberScore.BeatMap;
using MyBeatSaberScore.Utility;
using System;
using System.Collections.Generic;
using System.Text.Json;
using Newtonsoft.Json;
using System.Threading.Tasks;

namespace MyBeatSaberScore.APIs
{
    public static partial class ScoreSaber
    {
        private static readonly log4net.ILog _logger = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod()?.DeclaringType);

        private const string ApiBaseUrl = "https://scoresaber.com/api/v2";
        private const int DefaultRealmId = 1;
        public const int Ppv3RealmId = 2;

        public enum GetScoresResult
        {
            FAIL,
            CONTINUE,
            FINISH,
        }

        public static async Task<(GetScoresResult, PlayerScoreCollection)> GetPlayerScores(string playerId, int limit, int page)
        {
            string url = $"{ApiBaseUrl}/players/{Uri.EscapeDataString(playerId)}/scores?realmId={Ppv3RealmId}&personalBest=true&sort=recent&limit={limit}&page={page}";

            try
            {
                _logger.Info(url);
                var response = await HttpTool.GetAndDeserialize<V2PlayerScores>(url);
                if (response.metadata.page != page || response.metadata.totalPages < 0 ||
                    (response.data.Count == 0 && page <= response.metadata.totalPages && response.metadata.totalItems > 0))
                {
                    throw new JsonSerializationException("Unexpected ScoreSaber score pagination.");
                }

                var collection = new PlayerScoreCollection
                {
                    playerScores = response.data.ConvertAll(item => new PlayerScore
                    {
                        score = item.score.ToScore(),
                        leaderboard = item.leaderboard.ToLeaderboard()
                    }),
                    metadata = new Metadata
                    {
                        total = response.metadata.totalItems,
                        page = response.metadata.page,
                        itemsPerPage = response.metadata.itemsPerPage
                    }
                };
                return (page >= response.metadata.totalPages ? GetScoresResult.FINISH : GetScoresResult.CONTINUE, collection);
            }
            catch (Exception ex)
            {
                _logger.Warn($"{url}: {ex}");
            }

            return (GetScoresResult.FAIL, new PlayerScoreCollection());
        }

        public static async Task<LeaderboardInfo> GetLeaderboard(string hash, BeatMapDifficulty mapDifficulty, BeatMapMode mapMode)
        {
            int difficulty = mapDifficulty switch
            {
                BeatMapDifficulty.Easy => 1,
                BeatMapDifficulty.Normal => 3,
                BeatMapDifficulty.Hard => 5,
                BeatMapDifficulty.Expert => 7,
                BeatMapDifficulty.ExpertPlus => 9,
                _ => 1,
            };
            string mode = mapMode switch
            {
                BeatMapMode.Standard => "SoloStandard",
                BeatMapMode.OneSaber => "SoloOneSaber",
                BeatMapMode.NoArrows => "SoloNoArrows",
                BeatMapMode.Degree90 => "Solo90Degree",
                BeatMapMode.Degree360 => "Solo360Degree",
                BeatMapMode.Lightshow => "SoloLightshow",
                BeatMapMode.Lawless => "SoloLawless",
                BeatMapMode.GeneragedDegree90 => "SoloGenerated90Degree",
                BeatMapMode.GeneragedDegree360 => "SoloGenerated360Degree",
                _ => "SoloStandard",
            };
            string url = $"{ApiBaseUrl}/leaderboards/hash/{Uri.EscapeDataString(hash)}/{mode}/{difficulty}?realmId={Ppv3RealmId}";

            try
            {
                _logger.Info(url);
                var result = await HttpTool.GetAndDeserialize<V2Leaderboard>(url);
                return result.ToLeaderboard();
            }
            catch (Exception ex)
            {
                _logger.Warn($"{url}: {ex}");
            }

            return new LeaderboardInfo();
        }

        public static async Task<PlayerProfile> GetPlayerInfo(string playerId)
        {
            string profileUrl = $"{ApiBaseUrl}/players/{Uri.EscapeDataString(playerId)}/basic";
            string ppv3Url = $"{profileUrl}?realmId={Ppv3RealmId}";
            string defaultUrl = $"{profileUrl}?realmId={DefaultRealmId}";

            try
            {
                _logger.Info(ppv3Url);
                _logger.Info(defaultUrl);
                var ppv3Profile = HttpTool.GetAndDeserialize<V2PlayerProfile>(ppv3Url);
                var defaultProfile = HttpTool.GetAndDeserialize<V2PlayerProfile>(defaultUrl);
                await Task.WhenAll(ppv3Profile, defaultProfile);
                return (await ppv3Profile).ToProfile(await defaultProfile);
            }
            catch (Exception ex)
            {
                _logger.Warn($"{profileUrl}: {ex}");
            }

            return new PlayerProfile();
        }

        public class PlayerScoreCollection
        {
            public List<PlayerScore> playerScores { get; set; } = new();
            public Metadata metadata { get; set; } = new();
        }

        public class PlayerScore
        {
            public Score score { get; set; } = new();
            public LeaderboardInfo leaderboard { get; set; } = new();
        }

        public class Score
        {
            public long id { get; set; }
            public LeaderboardPlayerInfo leaderboardPlayerInfo { get; set; } = new();
            public long rank { get; set; }
            public long baseScore { get; set; }
            public long modifiedScore { get; set; }
            public double? accuracy { get; set; }
            public string? playOutcome { get; set; }
            public double pp { get; set; }
            public double weight { get; set; }
            public string modifiers { get; set; } = "";
            public double multiplier { get; set; }
            public long badCuts { get; set; }
            public long missedNotes { get; set; }
            public long maxCombo { get; set; }
            public bool fullCombo { get; set; }
            public long hmd { get; set; }
            public bool hasReplay { get; set; }
            public DateTimeOffset timeSet { get; set; } = new();
        }

        public class LeaderboardPlayerInfo
        {
            [System.Text.Json.Serialization.JsonConverter(typeof(StringOrLongConverter))]
            public string id { get; set; } = "";
            public string name { get; set; } = "";
            public string profilePicture { get; set; } = "";
            public string country { get; set; } = "";
            public long permissions { get; set; }
            public string role { get; set; } = "";
        }

        // カスタムコンバーター
        private class StringOrLongConverter : System.Text.Json.Serialization.JsonConverter<string>
        {
            public override string Read(ref System.Text.Json.Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            {
                if (reader.TokenType == System.Text.Json.JsonTokenType.Number)
                {
                    return reader.GetInt64().ToString();
                }
                return reader.GetString() ?? "";
            }

            public override void Write(System.Text.Json.Utf8JsonWriter writer, string value, JsonSerializerOptions options)
            {
                writer.WriteStringValue(value);
            }
        }

        public class LeaderboardInfo
        {
            public long id { get; set; }
            public string songHash
            {
                get
                {
                    return _songHash;
                }
                set
                {
                    _songHash = value.ToLower();
                }
            }
            public string songName { get; set; } = "";
            public string songSubName { get; set; } = "";
            public string songAuthorName { get; set; } = "";
            public string levelAuthorName { get; set; } = "";
            public Difficulty difficulty { get; set; } = new();
            public long maxScore { get; set; }
            public DateTimeOffset createdDate { get; set; }
            public DateTimeOffset? rankedDate { get; set; }
            public DateTimeOffset? qualifiedDate { get; set; }
            public DateTimeOffset? lovedDate { get; set; }
            public bool ranked { get; set; }
            public int? realmId { get; set; }
            public bool qualified { get; set; }
            public bool loved { get; set; }
            public double maxPP { get; set; }
            public double stars { get; set; }
            public bool positiveModifiers { get; set; }
            public long plays { get; set; }
            public long dailyPlays { get; set; }
            public string coverImage { get; set; } = "";
            public Score? playerScore { get; set; }
            public List<Difficulty> difficulties { get; set; } = new();

            private string _songHash = "";
        }

        public class Difficulty
        {
            // 旧形式との互換性を保つ
            public long leaderboardId { get; set; }
            
            // 新形式のプロパティ
            public long leaderboard
            {
                get => _difficulty > 0 ? _difficulty : leaderboardId;
                set
                {
                    _difficulty = value;
                    mapDifficulty = value switch
                    {
                        1 => BeatMapDifficulty.Easy,
                        3 => BeatMapDifficulty.Normal,
                        5 => BeatMapDifficulty.Hard,
                        7 => BeatMapDifficulty.Expert,
                        9 => BeatMapDifficulty.ExpertPlus,
                        _ => BeatMapDifficulty.Unknown,
                    };
                }
            }
            
            // 旧形式との互換性を保つ
            public long difficulty
            {
                get => _difficulty;
                set
                {
                    _difficulty = value;
                    mapDifficulty = value switch
                    {
                        1 => BeatMapDifficulty.Easy,
                        3 => BeatMapDifficulty.Normal,
                        5 => BeatMapDifficulty.Hard,
                        7 => BeatMapDifficulty.Expert,
                        9 => BeatMapDifficulty.ExpertPlus,
                        _ => BeatMapDifficulty.Unknown,
                    };
                }
            }
            
            public string gameMode
            {
                get
                {
                    return _gameMode;
                }
                set
                {
                    _gameMode = value;
                    mapMode = value switch
                    {
                        "SoloStandard" => BeatMapMode.Standard,
                        "SoloOneSaber" => BeatMapMode.OneSaber,
                        "SoloNoArrows" => BeatMapMode.NoArrows,
                        "SoloLightshow" => BeatMapMode.Lightshow,
                        "Solo90Degree" => BeatMapMode.Degree90,
                        "Solo360Degree" => BeatMapMode.Degree360,
                        "SoloLawless" => BeatMapMode.Lawless,
                        "SoloGenerated90Degree" => BeatMapMode.GeneragedDegree90,
                        "SoloGenerated360Degree" => BeatMapMode.GeneragedDegree360,
                        _ => BeatMapMode.Unknown,
                    };
                }
            }
            public string difficultyRaw { get; set; } = "";

            private string _gameMode = "";
            private long _difficulty;

            internal BeatMapMode mapMode;
            internal BeatMapDifficulty mapDifficulty;
        }

        public class Metadata
        {
            public long total { get; set; }
            public long page { get; set; }
            public long itemsPerPage { get; set; }
        }

        public class PlayerProfile
        {
            public string id { get; set; } = "";
            public string name { get; set; } = "";
            public string profilePicture { get; set; } = "Resources/_404.png";
            public string country { get; set; } = "";
            public double pp { get; set; }
            public long rank { get; set; }
            public long countryRank { get; set; }
            public string role { get; set; } = "";
            public string histories { get; set; } = "";
            public double permissions { get; set; }
            public bool banned { get; set; }
            public bool inactive { get; set; }
            public ScoreStats scoreStats { get; set; } = new();
        }

        public class ScoreStats
        {
            public long totalScore { get; set; }
            public long totalRankedScore { get; set; }
            public double averageRankedAccuracy { get; set; }
            public long totalPlayCount { get; set; }
            public long rankedPlayCount { get; set; }
            public long replaysWatched { get; set; }
        }
    }
}
