using UnityEngine;

namespace OurWorld.World
{
    public enum TennisScoreEvent
    {
        PointOnly = 0,
        FirstServeFault = 1,
        DoubleFault = 2,
        GameWon = 3,
        TieBreakStarted = 4,
        SetWon = 5,
        MatchWon = 6
    }

    /// <summary>
    /// Pure, allocation-free ITF Tennis scoring engine:
    /// - Points: 0 - 15 - 30 - 40, Deuce (40-40), Advantage (AD-40 / 40-AD)
    /// - Games &amp; Sets: configurable gamesPerSet (default 6), win by 2, 7-point Tie-Break at 6-6 (win by 2)
    /// - Serve rotation: alternates every game; in tie-break, initial server serves 1 point, then alternates every 2 points
    /// - Serve faults: 1st serve fault -> 2nd serve; 2nd serve fault -> Double Fault (point to receiver)
    /// </summary>
    public sealed class TennisScoringEngine
    {
        private static readonly string[] PointLabels = { "0", "15", "30", "40" };

        public int SetsToWin { get; private set; } = 1;
        public int GamesPerSet { get; private set; } = 6;
        public int TieBreakTarget { get; private set; } = 7;

        public int PlayerPoints { get; private set; }
        public int OpponentPoints { get; private set; }
        public int PlayerGames { get; private set; }
        public int OpponentGames { get; private set; }
        public int PlayerSets { get; private set; }
        public int OpponentSets { get; private set; }

        public bool IsTieBreak { get; private set; }
        public bool IsMatchOver { get; private set; }
        public bool PlayerWonMatch { get; private set; }
        public bool PlayerServes { get; private set; } = true;
        public int ServeAttempt { get; private set; } = 1; // 1 = 1st serve, 2 = 2nd serve

        public int CompletedSetsCount { get; private set; }
        private bool _tieBreakInitialPlayerServes;
        private readonly int[] _setPlayerGames = new int[5];
        private readonly int[] _setOpponentGames = new int[5];

        public bool IsDeuce => !IsTieBreak && PlayerPoints >= 3 && OpponentPoints >= 3 && PlayerPoints == OpponentPoints;
        public bool IsPlayerAdvantage => !IsTieBreak && PlayerPoints >= 4 && PlayerPoints == OpponentPoints + 1;
        public bool IsOpponentAdvantage => !IsTieBreak && OpponentPoints >= 4 && OpponentPoints == PlayerPoints + 1;
        public bool IsSecondServe => ServeAttempt >= 2;
        public bool IsDeuceCourtSide => ((PlayerPoints + OpponentPoints) % 2) == 0;

        public void Reset(int setsToWin = 1, int gamesPerSet = 6, bool playerServesFirst = true, int tieBreakTarget = 7)
        {
            SetsToWin = Mathf.Clamp(setsToWin, 1, 3);
            GamesPerSet = Mathf.Clamp(gamesPerSet, 1, 6);
            TieBreakTarget = Mathf.Clamp(tieBreakTarget, 5, 10);

            PlayerPoints = 0;
            OpponentPoints = 0;
            PlayerGames = 0;
            OpponentGames = 0;
            PlayerSets = 0;
            OpponentSets = 0;
            CompletedSetsCount = 0;
            for (int i = 0; i < _setPlayerGames.Length; i++)
            {
                _setPlayerGames[i] = 0;
                _setOpponentGames[i] = 0;
            }

            IsTieBreak = false;
            IsMatchOver = false;
            PlayerWonMatch = false;
            PlayerServes = playerServesFirst;
            _tieBreakInitialPlayerServes = playerServesFirst;
            ServeAttempt = 1;
        }

        /// <summary>
        /// Starts an official short-format Match Tie-Break (first to targetPoints, win by 2) as a 1-set match.
        /// </summary>
        public void ResetAsTieBreakMatch(int tieBreakTarget = 7, bool playerServesFirst = true)
        {
            Reset(setsToWin: 1, gamesPerSet: 1, playerServesFirst: playerServesFirst, tieBreakTarget: tieBreakTarget);
            IsTieBreak = true;
            _tieBreakInitialPlayerServes = playerServesFirst;
        }

        public void GetCompletedSetScore(int index, out int playerGames, out int opponentGames)
        {
            if (index < 0 || index >= CompletedSetsCount || index >= _setPlayerGames.Length)
            {
                playerGames = 0;
                opponentGames = 0;
                return;
            }
            playerGames = _setPlayerGames[index];
            opponentGames = _setOpponentGames[index];
        }

        /// <summary>
        /// Records a serve fault by the current server.
        /// First fault advances to 2nd serve; second fault triggers a Double Fault and awards the point to the receiver.
        /// </summary>
        public TennisScoreEvent RegisterServeFault(out bool receiverWonPoint, out bool wasDoubleFault)
        {
            receiverWonPoint = !PlayerServes;
            wasDoubleFault = false;
            if (IsMatchOver) return TennisScoreEvent.MatchWon;

            if (ServeAttempt == 1)
            {
                ServeAttempt = 2;
                return TennisScoreEvent.FirstServeFault;
            }

            // Second serve fault = Double Fault! Receiver wins the point.
            wasDoubleFault = true;
            TennisScoreEvent ev = AwardPoint(playerWonPoint: receiverWonPoint);
            return ev == TennisScoreEvent.PointOnly ? TennisScoreEvent.DoubleFault : ev;
        }

        /// <summary>
        /// Awards a point to player or opponent, advancing games, tie-breaks, sets, and match state.
        /// </summary>
        public TennisScoreEvent AwardPoint(bool playerWonPoint)
        {
            if (IsMatchOver) return TennisScoreEvent.MatchWon;

            ServeAttempt = 1;
            if (playerWonPoint) PlayerPoints++;
            else OpponentPoints++;

            if (IsTieBreak)
            {
                bool tbWon = (PlayerPoints >= TieBreakTarget || OpponentPoints >= TieBreakTarget)
                             && Mathf.Abs(PlayerPoints - OpponentPoints) >= 2;
                if (tbWon)
                {
                    bool playerWonTb = PlayerPoints > OpponentPoints;
                    if (playerWonTb) PlayerGames++;
                    else OpponentGames++;
                    return CompleteSet(playerWonSet: playerWonTb, fromTieBreak: true);
                }

                // Official tie-break serve rotation:
                // Point 0: initial server (1 point)
                // Points 1-2: other server (2 points), Points 3-4: initial server (2 points), etc.
                int totalTbPts = PlayerPoints + OpponentPoints;
                bool flip = (((totalTbPts + 1) / 2) % 2) == 1;
                PlayerServes = flip ? !_tieBreakInitialPlayerServes : _tieBreakInitialPlayerServes;
                return TennisScoreEvent.PointOnly;
            }

            // Standard game win condition: >= 4 points and lead >= 2 (handles 40-40 Deuce & Advantage)
            bool gameWon = (PlayerPoints >= 4 || OpponentPoints >= 4)
                           && Mathf.Abs(PlayerPoints - OpponentPoints) >= 2;
            if (!gameWon)
            {
                return TennisScoreEvent.PointOnly;
            }

            bool playerWonGame = PlayerPoints > OpponentPoints;
            PlayerPoints = 0;
            OpponentPoints = 0;
            if (playerWonGame) PlayerGames++;
            else OpponentGames++;

            // Alternate server every game
            PlayerServes = !PlayerServes;

            // Check set win (e.g. 6-4, 7-5)
            bool setWon = (PlayerGames >= GamesPerSet || OpponentGames >= GamesPerSet)
                          && Mathf.Abs(PlayerGames - OpponentGames) >= 2;
            if (setWon)
            {
                return CompleteSet(playerWonSet: PlayerGames > OpponentGames, fromTieBreak: false);
            }

            // Check tie-break trigger at GamesPerSet - GamesPerSet (6-6)
            if (PlayerGames == GamesPerSet && OpponentGames == GamesPerSet)
            {
                IsTieBreak = true;
                _tieBreakInitialPlayerServes = PlayerServes;
                return TennisScoreEvent.TieBreakStarted;
            }

            return TennisScoreEvent.GameWon;
        }

        private TennisScoreEvent CompleteSet(bool playerWonSet, bool fromTieBreak)
        {
            if (CompletedSetsCount < _setPlayerGames.Length)
            {
                _setPlayerGames[CompletedSetsCount] = PlayerGames;
                _setOpponentGames[CompletedSetsCount] = OpponentGames;
                CompletedSetsCount++;
            }

            if (playerWonSet) PlayerSets++;
            else OpponentSets++;

            PlayerPoints = 0;
            OpponentPoints = 0;
            IsTieBreak = false;

            if (fromTieBreak)
            {
                // Player who received first in the tie-break serves first in the next set
                PlayerServes = !_tieBreakInitialPlayerServes;
            }

            if (PlayerSets >= SetsToWin || OpponentSets >= SetsToWin)
            {
                IsMatchOver = true;
                PlayerWonMatch = PlayerSets > OpponentSets;
                return TennisScoreEvent.MatchWon;
            }

            PlayerGames = 0;
            OpponentGames = 0;
            return TennisScoreEvent.SetWon;
        }

        public string FormatPointScore(bool isEnglish)
        {
            if (IsMatchOver)
            {
                return PlayerWonMatch
                    ? (isEnglish ? "MATCH YOU" : "MAÇ SENİN")
                    : (isEnglish ? "MATCH RIVAL" : "MAÇ RAKİP");
            }

            if (IsTieBreak)
            {
                return $"TB {PlayerPoints}-{OpponentPoints}";
            }

            if (PlayerPoints >= 3 && OpponentPoints >= 3)
            {
                if (PlayerPoints == OpponentPoints) return isEnglish ? "40-40 (Deuce)" : "40-40 (Berabere)";
                return PlayerPoints > OpponentPoints
                    ? (isEnglish ? "AD-40 (You)" : "AV-40 (Sen)")
                    : (isEnglish ? "40-AD (Rival)" : "40-AV (Rakip)");
            }

            return $"{PointLabels[Mathf.Clamp(PlayerPoints, 0, 3)]}-{PointLabels[Mathf.Clamp(OpponentPoints, 0, 3)]}";
        }
    }
}
