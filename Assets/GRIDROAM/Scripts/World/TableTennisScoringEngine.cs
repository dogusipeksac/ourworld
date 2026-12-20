using UnityEngine;

namespace OurWorld.World
{
    public enum TableTennisScoreEvent
    {
        PointOnly = 0,
        GameWon = 1,
        MatchWon = 2
    }

    /// <summary>
    /// Pure, allocation-free ITTF Table Tennis scoring engine:
    /// - 11-point games, must win by 2 points (11-9, 12-10, 14-12...)
    /// - Serve alternates every 2 points, and EVERY SINGLE POINT at 10-10 (deuce) and beyond
    /// - Supports Best of 1, 3, or 5 games
    /// </summary>
    public sealed class TableTennisScoringEngine
    {
        public const int PointsToWinGame = 11;
        public const int WinByMargin = 2;

        public int GamesToWin { get; private set; } = 1;
        public int PlayerScore { get; private set; }
        public int RivalScore { get; private set; }
        public int PlayerGames { get; private set; }
        public int RivalGames { get; private set; }
        public bool PlayerServes { get; private set; } = true;
        public bool IsMatchOver { get; private set; }
        public bool PlayerWonMatch { get; private set; }

        private bool _gameInitialPlayerServes = true;

        public bool IsDeuceOrExtra => PlayerScore >= 10 && RivalScore >= 10;

        public int ServesRemainingForCurrentServer
        {
            get
            {
                if (IsDeuceOrExtra) return 1;
                int total = PlayerScore + RivalScore;
                return (total % 2 == 0) ? 2 : 1;
            }
        }

        public void Reset(int gamesToWin = 1, bool playerServesFirst = true)
        {
            GamesToWin = Mathf.Clamp(gamesToWin, 1, 3);
            PlayerScore = 0;
            RivalScore = 0;
            PlayerGames = 0;
            RivalGames = 0;
            IsMatchOver = false;
            PlayerWonMatch = false;
            _gameInitialPlayerServes = playerServesFirst;
            PlayerServes = playerServesFirst;
        }

        public TableTennisScoreEvent AwardPoint(bool playerWonPoint)
        {
            if (IsMatchOver) return TableTennisScoreEvent.MatchWon;

            if (playerWonPoint) PlayerScore++;
            else RivalScore++;

            bool gameOver = (PlayerScore >= PointsToWinGame || RivalScore >= PointsToWinGame)
                            && Mathf.Abs(PlayerScore - RivalScore) >= WinByMargin;

            if (gameOver)
            {
                bool playerWonGame = PlayerScore > RivalScore;
                if (playerWonGame) PlayerGames++;
                else RivalGames++;

                if (PlayerGames >= GamesToWin || RivalGames >= GamesToWin)
                {
                    IsMatchOver = true;
                    PlayerWonMatch = PlayerGames > RivalGames;
                    return TableTennisScoreEvent.MatchWon;
                }

                // Next game: alternate initial server
                PlayerScore = 0;
                RivalScore = 0;
                _gameInitialPlayerServes = !_gameInitialPlayerServes;
                PlayerServes = _gameInitialPlayerServes;
                return TableTennisScoreEvent.GameWon;
            }

            // ITTF Serve Alternation:
            // - Before 10-10: switch every 2 points
            // - At 10-10 and beyond: switch every 1 point
            int totalPts = PlayerScore + RivalScore;
            if (PlayerScore >= 10 && RivalScore >= 10)
            {
                bool flip = ((totalPts - 20) % 2) == 1;
                PlayerServes = flip ? !_gameInitialPlayerServes : _gameInitialPlayerServes;
            }
            else
            {
                bool flip = ((totalPts / 2) % 2) == 1;
                PlayerServes = flip ? !_gameInitialPlayerServes : _gameInitialPlayerServes;
            }

            return TableTennisScoreEvent.PointOnly;
        }
    }
}
