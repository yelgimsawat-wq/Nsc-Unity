using UnityEngine;

namespace Nsc.Match
{
    /// <summary>เงินของผู้เล่นเครื่องนี้ เซฟข้ามรอบด้วย PlayerPrefs</summary>
    /// shortcut: เซฟในเครื่อง ผู้เล่นแก้ค่าเองได้ — ย้ายไปเซิร์ฟเวอร์ถ้าเงินมีผลกับคนอื่น
    public static class PlayerWallet
    {
        private const string Key = "nsc.wallet.money";

        public static int Balance => PlayerPrefs.GetInt(Key, 0);

        public static void Add(int amount)
        {
            if (amount <= 0) return;
            PlayerPrefs.SetInt(Key, Balance + amount);
            PlayerPrefs.Save();
        }

        public static bool TrySpend(int amount)
        {
            if (amount <= 0 || Balance < amount) return false;
            PlayerPrefs.SetInt(Key, Balance - amount);
            PlayerPrefs.Save();
            return true;
        }
    }
}
