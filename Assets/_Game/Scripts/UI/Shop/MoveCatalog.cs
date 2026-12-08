using System.Collections.Generic;
using UnityEngine;

namespace Nsc.Shop
{
    [CreateAssetMenu(fileName = "MoveCatalog", menuName = "Nsc/Move Catalog")]
    public sealed class MoveCatalog : ScriptableObject
    {
        [SerializeField] List<MoveDefinition> moves = new List<MoveDefinition>();
        public IReadOnlyList<MoveDefinition> Moves => moves;

        public MoveDefinition Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var move in moves)
                if (move != null && move.Id == id) return move;
            return null;
        }

#if UNITY_EDITOR
        public void SetPreviewMoves(List<MoveDefinition> definitions) => moves = definitions;
#endif
    }
}
