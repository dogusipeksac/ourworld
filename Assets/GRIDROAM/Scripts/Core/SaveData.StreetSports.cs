using System;
using System.Collections.Generic;

namespace OurWorld.Core
{
    [Serializable]
    public class StreetSportsNeighborSaveEntry
    {
        public string id = string.Empty;
        public int friendship;
        public int rivalry;
        public int gamesPlayed;
        public int points;
        public int wins;
        public int goals;
    }

    public partial class SaveData
    {
        // Turkish Mahalle Street Sports & Pickup Games
        public int streetSportsMatchesPlayed;
        public int streetSportsWins;
        public int streetSportsDraws;
        public int streetSportsLosses;
        public int streetSportsGoalsScored;
        public int streetSportsPenaltiesScored;
        public int streetSportsTotalEarningsTl;
        public int streetSportsPlayerPoints;

        // Weekly Mahalle Calendar & Tournament
        public int streetSportsDayOfWeek;         // 0=Mon .. 6=Sun
        public int streetSportsWeekNumber = 1;
        public int streetSportsLastTournamentWeek;
        public int streetSportsTournamentsWon;

        // Mahalle Ball Consequences (Yard / Window)
        public int streetSportsWindowIncidents;
        public int streetSportsBallConfiscations;
        public int streetSportsTotalFinesTl;

        // Named Neighbour Relationships & Leaderboard Standings
        public List<StreetSportsNeighborSaveEntry> streetSportsNeighbors = new List<StreetSportsNeighborSaveEntry>();
    }
}
