using System;
using System.Collections.Generic;
using System.Linq;

namespace PaiSho.Domain
{
    /// <summary>
    /// Harmonic-ring victory per docs/RULES.md / live <c>HarmonyRingDetector</c>:
    /// a cycle of ≥ <see cref="MinRingSize"/> own flowers with wheel+clear-cardinal LoS edges
    /// whose polygon encloses the Mid Port.
    /// Mid is garden (0,0) — live index <see cref="BoardCoords.LiveMiddleGateIndex"/> (180),
    /// Domain stride-20 <see cref="BoardCoords.CenterPortCoordinate"/> (189). Enclosure uses
    /// garden x,z (same under both encodings via the BoardCoords bridge).
    /// </summary>
    public static class VictoryRules
    {
        public const int MinRingSize = 4;
        private const int MaxRingSearchSize = 10;

        public static bool HasHarmonicRing(Seat seat, IReadOnlyList<BoardPiece> pieces)
        {
            if (pieces == null || pieces.Count == 0)
                return false;

            var seatPieces = new List<BoardPiece>();
            var byCoord = new Dictionary<int, BoardPiece>();

            foreach (BoardPiece piece in pieces)
            {
                if (piece.Seat != seat || piece.IsGhost)
                    continue;

                seatPieces.Add(piece);
                byCoord[piece.Coordinate] = piece;
            }

            if (seatPieces.Count < MinRingSize)
                return false;

            Func<int, bool> isOccupied = c => byCoord.ContainsKey(c);
            Dictionary<int, List<int>> graph = BuildHarmonyGraph(seatPieces, isOccupied);

            var cycles = new List<List<int>>();
            var seen = new HashSet<string>();

            foreach (BoardPiece start in seatPieces)
            {
                if (!graph.TryGetValue(start.Coordinate, out List<int> neighbors) || neighbors.Count == 0)
                    continue;

                FindCycles(
                    start.Coordinate,
                    start.Coordinate,
                    new List<int> { start.Coordinate },
                    new HashSet<(int, int)>(),
                    graph,
                    cycles,
                    seen);
            }

            foreach (List<int> cycle in cycles)
            {
                if (cycle.Count >= MinRingSize && EnclosesMidPort(cycle))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Point-in-polygon enclosure of Mid Port in garden space (0,0).
        /// Equivalent to live <c>HarmonyRingDetector</c> over <see cref="BoardCoords.LiveMiddleGateIndex"/>.
        /// </summary>
        public static bool EnclosesMidPort(IReadOnlyList<int> cycleDomainCoords)
        {
            if (cycleDomainCoords == null || cycleDomainCoords.Count < 3)
                return false;

            // Order by angle around Mid — same as live EnclosesMiddleGate.
            var ordered = cycleDomainCoords
                .Select(c => BoardCoords.FromCoordinate(c))
                .OrderBy(g => Math.Atan2(g.Z, g.X))
                .ToList();

            // Mid Port garden (0,0) ↔ live 180 ↔ Domain 189.
            return PointInPolygon(0f, 0f, ordered);
        }

        /// <summary>
        /// Legacy name: Mid Port enclosure via polygon (not "all four Domain-189 ortho cells").
        /// </summary>
        public static bool IsCenterPortEncircled(ISet<int> loopCoords)
        {
            if (loopCoords == null || loopCoords.Count < 3)
                return false;

            return EnclosesMidPort(loopCoords.ToList());
        }

        private static Dictionary<int, List<int>> BuildHarmonyGraph(
            List<BoardPiece> seatPieces,
            Func<int, bool> isOccupied)
        {
            var graph = new Dictionary<int, List<int>>();
            foreach (BoardPiece piece in seatPieces)
                graph[piece.Coordinate] = new List<int>();

            for (int i = 0; i < seatPieces.Count; i++)
            {
                for (int j = i + 1; j < seatPieces.Count; j++)
                {
                    BoardPiece a = seatPieces[i];
                    BoardPiece b = seatPieces[j];
                    if (!AreInHarmony(a, b, isOccupied))
                        continue;

                    graph[a.Coordinate].Add(b.Coordinate);
                    graph[b.Coordinate].Add(a.Coordinate);
                }
            }

            return graph;
        }

        private static void FindCycles(
            int startCoord,
            int currentCoord,
            List<int> path,
            HashSet<(int, int)> usedEdges,
            Dictionary<int, List<int>> graph,
            List<List<int>> results,
            HashSet<string> seen)
        {
            if (!graph.TryGetValue(currentCoord, out List<int> neighbors))
                return;

            foreach (int neighbor in neighbors)
            {
                var edge = UndirectedEdge(currentCoord, neighbor);
                if (usedEdges.Contains(edge))
                    continue;

                if (neighbor == startCoord)
                {
                    if (path.Count >= MinRingSize)
                        AddCycle(path, results, seen);
                    continue;
                }

                if (path.Contains(neighbor) || path.Count >= MaxRingSearchSize)
                    continue;

                usedEdges.Add(edge);
                path.Add(neighbor);
                FindCycles(startCoord, neighbor, path, usedEdges, graph, results, seen);
                path.RemoveAt(path.Count - 1);
                usedEdges.Remove(edge);
            }
        }

        private static void AddCycle(List<int> path, List<List<int>> results, HashSet<string> seen)
        {
            string key = string.Join(",", path.OrderBy(c => c));
            if (!seen.Add(key))
                return;

            results.Add(new List<int>(path));
        }

        private static (int, int) UndirectedEdge(int a, int b) =>
            a <= b ? (a, b) : (b, a);

        private static bool PointInPolygon(float x, float y, List<GridPos> polygon)
        {
            bool inside = false;
            int count = polygon.Count;

            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                float xi = polygon[i].X;
                float yi = polygon[i].Z;
                float xj = polygon[j].X;
                float yj = polygon[j].Z;

                bool intersects = (yi > y) != (yj > y) &&
                                  x < (xj - xi) * (y - yi) / (yj - yi + 1e-12f) + xi;
                if (intersects)
                    inside = !inside;
            }

            return inside;
        }

        private static bool AreInHarmony(BoardPiece a, BoardPiece b, Func<int, bool> isOccupied)
        {
            return HarmonyRules.IsHarmony(
                a.Seat,
                b.Seat,
                a.Type,
                b.Type,
                a.Coordinate,
                b.Coordinate,
                a.LotusBlooming,
                b.LotusBlooming,
                isOccupied);
        }
    }
}
