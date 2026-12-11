using UnityEngine;
using PaiSho.Board;
using PaiSho.Domain;
using PaiSho.Pieces;

namespace PaiSho.Game
{
    public class HarmonyManager : MonoBehaviour
    {
        public static HarmonyManager Instance;

        private void Awake()
        {
            if (Instance != null && Instance != this)
                Destroy(gameObject);
            else
                Instance = this;
        }

        public bool IsHarmony(Piece a, Piece b)
        {
            if (a == null || b == null || a.IsGhost || b.IsGhost)
                return false;

            if (IsFlowerBlockedInGate(a) || IsFlowerBlockedInGate(b))
                return false;

            if (IsAdjacentToKnotweed(a) || IsAdjacentToKnotweed(b))
                return false;

            if (!a.CanFormHarmony() || !b.CanFormHarmony())
                return false;

            if (a.Owner != b.Owner)
                return false;

            if (!a.CanContributeToHarmony() || !b.CanContributeToHarmony())
                return false;

            // Type + clear cardinal LoS: Domain SoT (live stride-19 piece keys).
            return HarmonyRules.IsHarmonyOnLiveIndices(
                ToSeat(a.Owner),
                ToSeat(b.Owner),
                a.Type,
                b.Type,
                a.BoardCoordinate,
                b.BoardCoordinate,
                a.IsBlooming(),
                b.IsBlooming(),
                IsLiveCellOccupied);
        }

        public bool IsDisharmony(Piece a, Piece b)
        {
            if (a == null || b == null || a.IsGhost || b.IsGhost)
                return false;

            if (IsFlowerBlockedInGate(a) || IsFlowerBlockedInGate(b))
                return false;

            if (!a.CanBeDisharmonized() || !b.CanBeDisharmonized())
                return false;

            if (!a.CanFormDisharmony() || !b.CanFormDisharmony())
                return false;

            if (a.Owner == b.Owner)
                return false;

            return HarmonyRules.IsDisharmony(
                ToSeat(a.Owner),
                ToSeat(b.Owner),
                a.Type,
                b.Type,
                a.IsBlooming(),
                b.IsBlooming());
        }

        private static Seat ToSeat(Player player) => (Seat)(int)player;

        private static bool IsLiveCellOccupied(int liveIndex) =>
            BoardManager.Instance != null && BoardManager.Instance.GetPieceAt(liveIndex) != null;

        private static bool IsFlowerBlockedInGate(Piece piece)
        {
            return piece != null
                && PieceRules.IsFlower(piece.Type)
                && BoardUtils.IsGate(piece.BoardCoordinate);
        }

        private bool IsAdjacentToKnotweed(Piece piece)
        {
            foreach (int check in BoardUtils.GetAdjacentCoordinates(piece.GetPosition()))
            {
                Piece neighbor = BoardManager.Instance.GetPieceAt(check);
                if (neighbor != null && neighbor.Type == PieceType.Knotweed)
                    return true;
            }

            return false;
        }
    }
}
