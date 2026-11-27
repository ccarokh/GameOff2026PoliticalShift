namespace PoliticalShift.BallotMiniGame
{
    /// <summary>Wie eine Session des Wahlzettel-Minigames geendet hat.</summary>
    public enum BallotSessionResult
    {
        /// <summary>Rechtzeitig verlassen (Leertaste / Gamepad-B oder Ende der Test-Runde) - die Stimmen zählen.</summary>
        Left,

        /// <summary>Die Zeit ist abgelaufen, der Spieler wurde erwischt - die Stimmen verfallen.</summary>
        Caught,
    }
}
