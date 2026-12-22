namespace PaiSho.Domain
{
    /// <summary>
    /// Board point encoding. Live Unity / BoardUtils uses mid=180 stride-19 indices.
    /// Domain / match-API / <see cref="BoardCoords.LegalPoints"/> use stride 20 (center = 189).
    /// The same integer can name different cells under each encoding — never auto-detect.
    /// </summary>
    public enum BoardEncoding
    {
        /// <summary>Domain stride-20 (<see cref="BoardCoords.CoordStride"/>).</summary>
        Domain = 0,
        /// <summary>Live BoardUtils mid=180 stride-19 indices.</summary>
        Live = 1
    }
}
