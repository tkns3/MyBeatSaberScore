using MyBeatSaberScore.APIs;
using MyBeatSaberScore.Utility;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MyBeatSaberScore.Model
{
    public class ScoreSaberPlayHistory
    {
        readonly Dictionary<long, SpecificMapPlayHistory> _resultsByLeaderboardId = new();

        public void LoadFromLocalFile(string path)
        {
            Clear();

            if (File.Exists(path))
            {
                var list = Json.DeserializeFromLocalFile<List<PlayResult>>(path);
                list?.ForEach(result => Add(result));
            }
        }

        public void SaveToLocalFile(string path)
        {
            var results = _resultsByLeaderboardId.Values.SelectMany(history => history.Results);
            Json.SerializeToLocalFileAtomic(results.OrderBy(result => result.timeSet), path);
        }

        internal ScoreSaberPlayHistory Clone()
        {
            var history = new ScoreSaberPlayHistory();
            foreach (var result in _resultsByLeaderboardId.Values.SelectMany(history => history.Results))
            {
                history.Add(result);
            }
            return history;
        }

        public void Clear()
        {
            _resultsByLeaderboardId.Clear();
        }

        public void Add(PlayResult result)
        {
            if (!_resultsByLeaderboardId.ContainsKey(result.leaderboardId))
            {
                _resultsByLeaderboardId[result.leaderboardId] = new();
            }
            _resultsByLeaderboardId[result.leaderboardId].Add(result);
        }

        public void Add(ScoreSaber.PlayerScore score)
        {
            Add(new PlayResult
            {
                id = score.score.id,
                leaderboardId = score.leaderboard.id,
                rank = score.score.rank,
                baseScore = score.score.baseScore,
                modifiedScore = score.score.modifiedScore,
                pp = score.score.pp,
                weight = score.score.weight,
                modifiers = score.score.modifiers,
                multiplier = score.score.multiplier,
                badCuts = score.score.badCuts,
                missedNotes = score.score.missedNotes,
                maxCombo = score.score.maxCombo,
                fullCombo = score.score.fullCombo,
                hmd = score.score.hmd,
                hasReplay = score.score.hasReplay,
                playOutcome = score.score.playOutcome,
                timeSet = score.score.timeSet
            });
        }

        public SpecificMapPlayHistory GetSpecificMapPlayHistory(long leaderboardId)
        {
            if (_resultsByLeaderboardId.ContainsKey(leaderboardId))
            {
                return _resultsByLeaderboardId[leaderboardId];
            }
            return new();
        }

        public class PlayResult
        {
            public long id { get; set; }

            public long leaderboardId { get; set; }

            public long rank { get; set; }

            public long baseScore { get; set; }

            public long modifiedScore { get; set; }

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

            public string? playOutcome { get; set; }

            public DateTimeOffset timeSet { get; set; }
        }

        public class SpecificMapPlayHistory
        {
            readonly SortedList<DateTimeOffset, PlayResult> _results = new();

            internal IEnumerable<PlayResult> Results => _results.Values;

            public void Add(PlayResult result)
            {
                // Old caches omitted fractional seconds. Preserve the existing history entry for that play.
                var second = result.timeSet.AddTicks(-(result.timeSet.Ticks % TimeSpan.TicksPerSecond));
                if (second != result.timeSet && _results.TryGetValue(second, out var legacy) && legacy.id == result.id)
                {
                    return;
                }
                _ = _results.TryAdd(result.timeSet, result);
            }

            public int Count { get { return _results.Count; } }

            public long LatestChange(bool unmodified = false)
            {
                long ScoreOf(PlayResult result) => unmodified ? result.baseScore : result.modifiedScore;

                if (_results.Count > 1)
                {
                    return ScoreOf(_results.Values[^1]) - ScoreOf(_results.Values[^2]);
                }
                else if (_results.Count == 1)
                {
                    return ScoreOf(_results.Values[0]);
                }
                else
                {
                    return 0;
                }
            }

            public bool IsFirstClear()
            {
                if (_results.Count > 1)
                {
                    return !IsFailure(_results.Values[^1]) && IsFailure(_results.Values[^2]);
                }
                else if (_results.Count == 1)
                {
                    return !IsFailure(_results.Values[0]);
                }
                else
                {
                    return false;
                }
            }

            private static bool IsFailure(PlayResult result)
            {
                return (result.playOutcome != null && result.playOutcome != "CLEAR") ||
                    ScoreBase.IsFailureByConfig(result.modifiers);

            }
        }

    }
}
