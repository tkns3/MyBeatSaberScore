using MyBeatSaberScore.APIs;
using MyBeatSaberScore.Utility;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MyBeatSaberScore.Model
{
    internal class ScoreSaberUserData
    {
        private static readonly log4net.ILog _logger = log4net.LogManager.GetLogger(typeof(ScoreSaberUserData));

        /// <summary>
        /// ScoreSaberのProfileId
        /// </summary>
        public string ProfileId { get; private set; } = "";

        /// <summary>
        /// ScoreSaberのProfile
        /// </summary>
        public APIs.ScoreSaber.PlayerProfile Profile { get; private set; } = new();

        /// <summary>
        /// Profileをロード済みかどうか
        /// </summary>
        public bool IsExistProfile { get; private set; }

        /// <summary>
        /// プレイ済みマップ。キー「PlayerScore.leaderboard.id」
        /// </summary>
        public Dictionary<long, ScoreSaber.PlayerScore> PlayedScores { get; private set; } = new();

        /// <summary>
        /// プレイ(スコア更新)の履歴
        /// </summary>
        public ScoreSaberPlayHistory PlayHistory { get; private set; } = new();

        private readonly string _legacyScoresPath = "";
        private readonly string _legacyProfilePath = "";
        private bool _hasPpv3Scores;
        private ScoreSaber.PlayerProfile? _ppv3Profile;

        /// <summary>
        /// ScoreSaberから取得した全スコアの保存先パス
        /// </summary>
        private readonly string _scoresPath = "";

        /// <summary>
        /// プレイ履歴の保存先パス
        /// </summary>
        private readonly string _historyPath = "";

        /// <summary>
        /// プロファイルデータの保存先パス
        /// </summary>
        private readonly string _profilePath = "";

        public ScoreSaberUserData()
        {
        }

        public ScoreSaberUserData(string profileId)
        {
            ProfileId = profileId;
            var userDir = Path.Combine("data", "users", ProfileId);
            _legacyScoresPath = Path.Combine(userDir, "scores.json");
            _legacyProfilePath = Path.Combine(userDir, "profile.json");
            _scoresPath = Path.Combine(userDir, "scores-ppv3.json");
            _profilePath = Path.Combine(userDir, "profile-ppv3.json");
            _historyPath = Path.Combine(userDir, "history.json");
            _hasPpv3Scores = File.Exists(_scoresPath);
            IsExistProfile = LoadProfileFromLocalFile();
        }

        private bool LoadProfileFromLocalFile()
        {
            _ppv3Profile = Json.DeserializeFromLocalFile<ScoreSaber.PlayerProfile>(_profilePath);
            if (_ppv3Profile?.id != ProfileId) _ppv3Profile = null;

            var profile = _ppv3Profile;
            if (!_hasPpv3Scores && (IsUsingLegacyScores || profile == null))
            {
                profile = Json.DeserializeFromLocalFile<ScoreSaber.PlayerProfile>(_legacyProfilePath);
            }
            bool hasProfile = profile?.id == ProfileId;
            Profile = hasProfile ? profile! : new ScoreSaber.PlayerProfile { id = ProfileId };
            return hasProfile || _ppv3Profile != null;
        }

        private bool IsUsingLegacyScores => !_hasPpv3Scores && File.Exists(_legacyScoresPath);

        private void LoadScoresFromLocalFile()
        {
            var collection = Json.DeserializeFromLocalFile<ScoreSaber.PlayerScoreCollection>(_scoresPath);
            _hasPpv3Scores = collection != null;
            collection ??= Json.DeserializeFromLocalFile<ScoreSaber.PlayerScoreCollection>(_legacyScoresPath);
            if (collection != null)
            {
                foreach (var score in collection.playerScores)
                {
                    PlayedScores[score.leaderboard.id] = score;
                    PlayHistory.Add(score);
                }
            }
        }

        public void LoadAllFromLocalFile()
        {
            if (ProfileId.Length == 0) return;

            Profile = new();
            PlayedScores.Clear();
            PlayHistory.Clear();

            PlayHistory.LoadFromLocalFile(_historyPath);
            LoadScoresFromLocalFile();
            IsExistProfile = LoadProfileFromLocalFile();
        }

        private void SaveScores(Dictionary<long, ScoreSaber.PlayerScore> scores, ScoreSaberPlayHistory history)
        {
            var collection = new ScoreSaber.PlayerScoreCollection
            {
                playerScores = scores.Values.ToList()
            };
            collection.metadata.total = scores.Count;
            history.SaveToLocalFile(_historyPath);
            Json.SerializeToLocalFileAtomic(collection, _scoresPath);
            PlayedScores = scores;
            PlayHistory = history;
            _hasPpv3Scores = true;
            Profile = _ppv3Profile ?? new ScoreSaber.PlayerProfile { id = ProfileId };
        }

        public bool FetchLatestProfile()
        {
            var task = FetchLatestProfileAsync();
            task.Wait();
            return task.Result;
        }

        public async Task<bool> FetchLatestProfileAsync()
        {
            var profile = await ScoreSaber.GetPlayerInfo(ProfileId);
            if (profile.id.Length > 0 && profile.id.Equals(ProfileId))
            {
                try
                {
                    Json.SerializeToLocalFileAtomic(profile, _profilePath);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
                {
                    _logger.Warn("Unable to save the ScoreSaber profile.", ex);
                    return false;
                }
                _ppv3Profile = profile;
                if (!IsUsingLegacyScores)
                {
                    Profile = profile;
                }
                IsExistProfile = true;
                return true;
            }
            else
            {
                return false;
            }
        }

        public FetchLatestScoresExecuter FetchLatestScores(bool isGetAll)
        {
            return new FetchLatestScoresExecuter(this, isGetAll);
        }

        public class FetchLatestScoresExecuter : IStepExecuter
        {
            private readonly ScoreSaberUserData _self;
            private readonly int _totalStep;
            private int _finishedStep;
            private readonly bool _isGetAll;
            private ScoreSaber.GetScoresResult _getResult = ScoreSaber.GetScoresResult.CONTINUE; // スコアセイバーからの取得に成功したかどうか
            private readonly Dictionary<long, ScoreSaber.PlayerScore> _receivedScores = new();
            private int _page = 1;
            private IStepExecuter.Status _status = IStepExecuter.Status.Processing;

            public FetchLatestScoresExecuter(ScoreSaberUserData self, bool isGetAll)
            {
                _self = self;
                _isGetAll = isGetAll || !_self._hasPpv3Scores;
                long playCount = _self._ppv3Profile?.scoreStats.totalPlayCount ?? _self.Profile.scoreStats.totalPlayCount;
                var predict = _isGetAll ? Math.Max(playCount, _self.PlayedScores.Count) : Math.Max(0, playCount - _self.PlayedScores.Count);
                _totalStep = (int)Math.Ceiling((double)predict / 100) + 1; // 通信N回 + 構築1回 ※通信回数は予測なので前後する可能性あり
                _finishedStep = 0;
            }

            public int TotalStepCount { get => _totalStep; }

            public int FinishedStepCount { get => _finishedStep; }

            public IStepExecuter.Status CurrentStatus { get => _status; }

            public IStepExecuter.Status ExecuteStep()
            {
                if (_getResult == ScoreSaber.GetScoresResult.CONTINUE)
                {
                    FetchNextPartScores();
                    _finishedStep = Math.Max(_finishedStep + 1, _totalStep - 1);
                    _status = IStepExecuter.Status.Processing;
                    return _status;
                }
                else if (_getResult == ScoreSaber.GetScoresResult.FINISH)
                {
                    try
                    {
                        var scores = _isGetAll
                            ? new Dictionary<long, ScoreSaber.PlayerScore>()
                            : new Dictionary<long, ScoreSaber.PlayerScore>(_self.PlayedScores);
                        var history = _self.PlayHistory.Clone();
                        foreach (var (leaderboardId, score) in _receivedScores)
                        {
                            scores[leaderboardId] = score;
                            history.Add(score);
                        }
                        _self.SaveScores(scores, history);
                        _finishedStep = _totalStep;
                        _status = IStepExecuter.Status.Completed;
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
                    {
                        _logger.Warn("Unable to save ScoreSaber scores.", ex);
                        _status = IStepExecuter.Status.Failed;
                    }
                    return _status;
                }
                else
                {
                    _status = IStepExecuter.Status.Failed;
                    return _status;
                }
            }

            private void FetchNextPartScores()
            {
                var task = ScoreSaber.GetPlayerScores(_self.ProfileId, limit: 100, page: _page);
                task.Wait();
                (_getResult, var collection) = task.Result;

                if (_getResult == ScoreSaber.GetScoresResult.FAIL)
                {
                    return;
                }

                foreach (var score in collection.playerScores)
                {
                    long leaderboardId = score.leaderboard.id;
                    _receivedScores.TryAdd(leaderboardId, score);
                    if (!_isGetAll && _self.PlayedScores.TryGetValue(leaderboardId, out var played) &&
                        played.score.id == score.score.id && played.score.timeSet == score.score.timeSet)
                    {
                        _getResult = ScoreSaber.GetScoresResult.FINISH;
                    }
                }

                _page++;
            }
        }
    }
}
