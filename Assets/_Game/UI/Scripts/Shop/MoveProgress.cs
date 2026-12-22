using UnityEngine;
using Nsc.Match;

namespace Nsc.Shop
{
    // shortcut: เซฟและเงินอยู่ในเครื่องเดียวกันตาม PlayerWallet; ย้ายไป server ถ้าร้านมีผลกับผู้เล่นอื่น
    public static class MoveProgress
    {
        const string OwnedPrefix = "nsc.shop.owned.";
        const string SlotPrefix = "nsc.shop.slot.";
        public const int SlotCount = 3;

        public static bool Owns(MoveDefinition move) => Valid(move) && PlayerPrefs.GetInt(OwnedPrefix + move.Id, 0) == 1;
        public static string EquippedId(int slot) => InRange(slot) ? PlayerPrefs.GetString(SlotPrefix + slot, "") : "";

        public static bool Buy(MoveDefinition move)
        {
            if (!Valid(move) || Owns(move) || !PlayerWallet.TrySpend(move.Price)) return false;
            PlayerPrefs.SetInt(OwnedPrefix + move.Id, 1);
            PlayerPrefs.Save();
            return true;
        }

        public static bool Sell(MoveDefinition move)
        {
            if (!Owns(move)) return false;
            PlayerPrefs.SetInt(OwnedPrefix + move.Id, 0);
            for (int i = 0; i < SlotCount; i++)
                if (EquippedId(i) == move.Id) PlayerPrefs.DeleteKey(SlotPrefix + i);
            PlayerPrefs.Save();
            PlayerWallet.Add(move.Price / 2);
            return true;
        }

        public static bool Equip(int slot, MoveDefinition move)
        {
            if (!InRange(slot) || !Owns(move)) return false;
            for (int i = 0; i < SlotCount; i++)
                if (i != slot && EquippedId(i) == move.Id) PlayerPrefs.DeleteKey(SlotPrefix + i);
            PlayerPrefs.SetString(SlotPrefix + slot, move.Id);
            PlayerPrefs.Save();
            return true;
        }

        public static void ClearSlot(int slot)
        {
            if (!InRange(slot)) return;
            PlayerPrefs.DeleteKey(SlotPrefix + slot);
            PlayerPrefs.Save();
        }

        static bool Valid(MoveDefinition move) => move != null && !string.IsNullOrWhiteSpace(move.Id) && move.Price > 0;
        static bool InRange(int slot) => slot >= 0 && slot < SlotCount;
    }
}
