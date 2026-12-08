using UnityEngine;

namespace Nsc.Shop
{
    public enum MovePart { Leg, Arm }

    [CreateAssetMenu(fileName = "Move", menuName = "Nsc/Shop Move")]
    public sealed class MoveDefinition : ScriptableObject
    {
        [SerializeField] string id;
        [SerializeField] string displayName;
        [TextArea(2, 3)] [SerializeField] string description;
        [SerializeField] MovePart part;
        [Min(1)] [SerializeField] int price = 100;

        public string Id => id;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public string Description => description;
        public MovePart Part => part;
        public int Price => price;

#if UNITY_EDITOR
        public void SetPreviewData(string moveId, string title, string detail, MovePart movePart, int cost)
        {
            id = moveId;
            displayName = title;
            description = detail;
            part = movePart;
            price = cost;
        }
#endif
    }
}
