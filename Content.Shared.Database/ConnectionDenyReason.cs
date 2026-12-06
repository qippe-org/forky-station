namespace Content.Shared.Database
{
    /*
     * Editing the numbers here may obliterate DB records, you have been warned.
     * Adding new types is fine (or even renaming), but do not remove or change them.
     *
     * These values are also part of the public contract with external tools that
     * read the database, such as SS14.Admin. Treat them as append-only.
     */
    /// <summary>
    ///     Why a connection attempt was rejected.
    /// </summary>
    /// <remarks>
    ///     This lives in the shared assembly so both the server and the client can use it.
    ///     The client needs it to label connection log entries.
    /// </remarks>
    public enum ConnectionDenyReason : byte
    {
        Ban = 0,
        Whitelist = 1,
        Full = 2,
        Panic = 3,
        /*
         * If baby jail is removed, please reserve this value for as long as can reasonably be done to prevent causing ambiguity in connection denial reasons.
         * Reservation by commenting out the value is likely sufficient for this purpose, but may impact projects which depend on SS14 like SS14.Admin.
         *
         * Edit: It has
         */
        BabyJail = 4,
        /// Results from rejected connections with external API checking tools
        IPChecks = 5,
        /// Results from rejected connections who are authenticated but have no modern hwid associated with them.
        NoHwid = 6
    }
}
