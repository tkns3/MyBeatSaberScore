using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace MyBeatSaberScore.APIs
{
    public static partial class ScoreSaber
    {
        private sealed class V2PlayerScores
        {
            [JsonProperty(Required = Required.Always)]
            public List<V2PlayerScore> data { get; set; } = new();
            [JsonProperty(Required = Required.Always)]
            public V2Pagination metadata { get; set; } = new();
        }

        private sealed class V2Pagination
        {
            [JsonProperty(Required = Required.Always)]
            public int page { get; set; }
            public int itemsPerPage { get; set; }
            [JsonProperty(Required = Required.Always)]
            public int totalItems { get; set; }
            [JsonProperty(Required = Required.Always)]
            public int totalPages { get; set; }
        }

        private sealed class V2PlayerScore
        {
            [JsonProperty(Required = Required.Always)]
            public V2Score score { get; set; } = new();
            [JsonProperty(Required = Required.Always)]
            public V2Leaderboard leaderboard { get; set; } = new();
        }

        private sealed class V2Score
        {
            [JsonProperty(Required = Required.Always)]
            public long id { get; set; }
            public long rank { get; set; }
            public long unmodifiedScore { get; set; }
            public long modifiedScore { get; set; }
            public double? accuracy { get; set; }
            [JsonProperty(Required = Required.Always)]
            public double pp { get; set; }
            public double weight { get; set; }
            public string[]? mods { get; set; }
            public long badCuts { get; set; }
            public long missedNotes { get; set; }
            public long maxCombo { get; set; }
            public bool fullCombo { get; set; }
            public bool hasReplay { get; set; }
            public long? legacyHmdId { get; set; }
            public string? playOutcome { get; set; }
            [JsonProperty(Required = Required.Always)]
            public DateTimeOffset createdAt { get; set; }

            public Score ToScore() => new()
            {
                id = id,
                rank = rank,
                baseScore = unmodifiedScore,
                modifiedScore = modifiedScore,
                accuracy = accuracy,
                pp = pp,
                weight = weight,
                modifiers = string.Join(",", mods ?? Array.Empty<string>()),
                multiplier = unmodifiedScore == 0 ? 0 : (double)modifiedScore / unmodifiedScore,
                badCuts = badCuts,
                missedNotes = missedNotes,
                maxCombo = maxCombo,
                fullCombo = fullCombo,
                hasReplay = hasReplay,
                hmd = legacyHmdId ?? 0,
                playOutcome = playOutcome,
                timeSet = createdAt
            };
        }

        private sealed class V2Leaderboard
        {
            [JsonProperty(Required = Required.Always)]
            public long id { get; set; }
            [JsonProperty(Required = Required.Always)]
            public V2Map map { get; set; } = new();
            [JsonProperty(Required = Required.Always)]
            public V2Difficulty difficulty { get; set; } = new();
            public long maxScore { get; set; }
            public long? legacyMaxScore { get; set; }
            public int totalScores { get; set; }
            public int dailyScores { get; set; }
            public DateTimeOffset createdAt { get; set; }
            [JsonProperty(Required = Required.Always)]
            public V2Realm realm { get; set; } = new();

            public LeaderboardInfo ToLeaderboard()
            {
                // Realm 2 can also return unranked scores from the Default realm.
                bool isPpv3 = realm.realmId == Ppv3RealmId;
                bool isRanked = isPpv3 && realm.leaderboardStatus == "RANKED";
                return new LeaderboardInfo
                {
                    id = id,
                    songHash = map.hash,
                    songName = map.songName ?? "",
                    songSubName = map.songSubName ?? "",
                    songAuthorName = map.songAuthorName ?? "",
                    levelAuthorName = map.levelAuthorName ?? "",
                    coverImage = map.coverUrl ?? "",
                    difficulty = new Difficulty
                    {
                        leaderboardId = id,
                        difficulty = difficulty.difficulty,
                        gameMode = difficulty.gameMode,
                        difficultyRaw = difficulty.rawDifficulty ?? ""
                    },
                    maxScore = maxScore > 0 ? maxScore : legacyMaxScore ?? 0,
                    createdDate = createdAt,
                    realmId = realm.realmId,
                    ranked = isRanked,
                    rankedDate = isRanked ? realm.rankedAt : null,
                    stars = isRanked ? realm.stars : 0,
                    qualified = isPpv3 && realm.leaderboardStatus == "QUALIFIED",
                    qualifiedDate = isPpv3 ? realm.qualifiedAt : null,
                    loved = isPpv3 && realm.leaderboardStatus == "LOVED",
                    lovedDate = isPpv3 ? realm.lovedAt : null,
                    positiveModifiers = realm.positiveModifiers,
                    plays = totalScores,
                    dailyPlays = dailyScores
                };
            }
        }

        private sealed class V2Map
        {
            [JsonProperty(Required = Required.Always)]
            public string hash { get; set; } = "";
            public string? songName { get; set; }
            public string? songSubName { get; set; }
            public string? songAuthorName { get; set; }
            public string? levelAuthorName { get; set; }
            public string? coverUrl { get; set; }
        }

        private sealed class V2Difficulty
        {
            [JsonProperty(Required = Required.Always)]
            public int difficulty { get; set; }
            [JsonProperty(Required = Required.Always)]
            public string gameMode { get; set; } = "";
            public string? rawDifficulty { get; set; }
        }

        private sealed class V2Realm
        {
            [JsonProperty(Required = Required.Always)]
            public int realmId { get; set; }
            [JsonProperty(Required = Required.Always)]
            public string leaderboardStatus { get; set; } = "";
            public bool positiveModifiers { get; set; }
            public double stars { get; set; }
            public DateTimeOffset? rankedAt { get; set; }
            public DateTimeOffset? qualifiedAt { get; set; }
            public DateTimeOffset? lovedAt { get; set; }
        }

        private sealed class V2PlayerProfile
        {
            [JsonProperty(Required = Required.Always)]
            public string id { get; set; } = "";
            public string? name { get; set; }
            public string? avatar { get; set; }
            public string? country { get; set; }
            public string? role { get; set; }
            public double permissions { get; set; }
            public bool banned { get; set; }
            public bool inactive { get; set; }
            [JsonProperty(Required = Required.Always)]
            public V2PlayerStats stats { get; set; } = new();

            public PlayerProfile ToProfile(V2PlayerProfile defaultProfile)
            {
                if (stats.realmId != Ppv3RealmId || defaultProfile.stats.realmId != DefaultRealmId || defaultProfile.id != id)
                {
                    throw new JsonSerializationException("Expected PPv3 and Default profiles for the same player.");
                }

                // PPv3 stats only cover that realm's leaderboards. Default includes all played maps.
                var allMaps = defaultProfile.stats;
                return new PlayerProfile
                {
                    id = id,
                    name = name ?? "",
                    profilePicture = avatar ?? "",
                    country = country ?? "",
                    pp = stats.totalPP,
                    rank = stats.rank,
                    countryRank = stats.countryRank,
                    role = role ?? "",
                    permissions = permissions,
                    banned = banned,
                    inactive = inactive,
                    scoreStats = new ScoreStats
                    {
                        totalScore = allMaps.totalScore,
                        totalRankedScore = stats.totalRankedScore,
                        averageRankedAccuracy = stats.averageAccuracy,
                        totalPlayCount = allMaps.totalPlayedLeaderboards,
                        rankedPlayCount = stats.totalPlayedRankedLeaderboards,
                        replaysWatched = allMaps.totalReplayViews
                    }
                };
            }
        }

        private sealed class V2PlayerStats
        {
            [JsonProperty(Required = Required.Always)]
            public int realmId { get; set; }
            public double totalPP { get; set; }
            public long rank { get; set; }
            public long countryRank { get; set; }
            public long totalScore { get; set; }
            public long totalRankedScore { get; set; }
            public double averageAccuracy { get; set; }
            public long totalPlayedLeaderboards { get; set; }
            public long totalPlayedRankedLeaderboards { get; set; }
            public long totalReplayViews { get; set; }
        }
    }
}
