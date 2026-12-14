using System;
using System.Collections.Generic;
using OurWorld.Core;
using OurWorld.Player;
using OurWorld.UI;
using UnityEngine;

namespace OurWorld.World
{
    /// <summary>
    /// Pillar 4A: Persistent Neighbor Friendships, Phone Coffee Hangouts, Permanent Shop Discounts
    /// and 4v4 Tactical Arena / Sports Squad Invites:
    /// - 6 beloved Sultanbeyli contacts with saved friendship scores (0..100).
    /// - Tier 1 (0-39): Tanıdık | Tier 2 (40-69): Komşu (%10 Shop Discount) | Tier 3 (70+): Yakın Dost (%20 Discount + Squad Ally!).
    /// - Call any contact for a warm neighborhood coffee meetup, send gifts, or invite them to fight alongside you in 4v4 Tactical Arena!
    /// </summary>
    public sealed class SocialContactsAndSquadManager : MonoBehaviour
    {
        public static SocialContactsAndSquadManager Instance { get; private set; }

        public struct FriendContactDef
        {
            public string Id;
            public string Name;
            public string RoleTr;
            public string RoleEn;
            public string PerkTr;
            public string PerkEn;
            public Vector3 HangoutPos;
            public OurWorldIconId IconId;
        }

        public static readonly FriendContactDef[] Contacts =
        {
            new FriendContactDef
            {
                Id = "fr_huseyin", Name = "Hüseyin Abi",
                RoleTr = "Selman Bakkal · No:58", RoleEn = "Selman Market Owner",
                PerkTr = "Bakkal & Market %10-%20 İndirim", PerkEn = "10%-20% Market Discount",
                HangoutPos = new Vector3(4.5f, 0.2f, 5.5f), IconId = OurWorldIconId.FoodFruit
            },
            new FriendContactDef
            {
                Id = "fr_riza", Name = "Rıza Abi",
                RoleTr = "95 Selman Çay Ocağı", RoleEn = "95 Tea House Host",
                PerkTr = "Kahve Buluşmasında +35 Enerji", PerkEn = "+35 Energy on Coffee Meetups",
                HangoutPos = new Vector3(-20f, 0.2f, 68f), IconId = OurWorldIconId.FoodCoffee
            },
            new FriendContactDef
            {
                Id = "fr_tarik", Name = "Tarık Usta",
                RoleTr = "No:73 Oto Tamir & Modifiye", RoleEn = "No:73 Master Mechanic",
                PerkTr = "Garaj & Modifiye İndirimi + Arena Yoldaşı", PerkEn = "Garage Discount + Arena Ally",
                HangoutPos = new Vector3(24.5f, 0.2f, 6.0f), IconId = OurWorldIconId.GarageWrench
            },
            new FriendContactDef
            {
                Id = "fr_haydar", Name = "Haydar Usta",
                RoleTr = "Havadis Taş Fırını", RoleEn = "Havadis Stone Bakery",
                PerkTr = "Buluşmada Sıcak Simit Hediyesi", PerkEn = "Free Warm Simit on Meetup",
                HangoutPos = new Vector3(-22f, 0.2f, 184f), IconId = OurWorldIconId.FoodSimit
            },
            new FriendContactDef
            {
                Id = "fr_mert", Name = "Mert",
                RoleTr = "4v4 Arena & Halı Saha Kaptanı", RoleEn = "4v4 Arena & Pitch Captain",
                PerkTr = "4v4 Taktik Arena & Spor Takım Arkadaşı", PerkEn = "4v4 Tactical Arena & Sports Ally",
                HangoutPos = new Vector3(-14f, 0.2f, -28f), IconId = OurWorldIconId.WeaponAk
            },
            new FriendContactDef
            {
                Id = "fr_zeynep", Name = "Zeynep",
                RoleTr = "Kuzey Plaza AVM Stil & Fotoğrafçı", RoleEn = "Kuzey Plaza Mall Style & Photo Guide",
                PerkTr = "AVM Alışveriş İndirimi + Fotoğraf İpuçları", PerkEn = "Mall Discount + Photo Tips",
                HangoutPos = new Vector3(-116f, 0.2f, -56f), IconId = OurWorldIconId.CameraPhoto
            }
        };

        private float _lastMeetupTime = -99f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null || FindAnyObjectByType<PlayerModeController>() == null) return;
            GameObject go = new GameObject("OurWorld_SocialContacts");
            go.AddComponent<SocialContactsAndSquadManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        public static int GetPoints(string contactId)
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (d == null || d.friendContactIds == null || d.friendPoints == null) return 15;
            int idx = d.friendContactIds.IndexOf(contactId);
            return idx >= 0 && idx < d.friendPoints.Count ? d.friendPoints[idx] : 15;
        }

        public static void AddPoints(string contactId, int delta)
        {
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return;
            SaveData d = sm.Data;
            if (d.friendContactIds == null) d.friendContactIds = new List<string>();
            if (d.friendPoints == null) d.friendPoints = new List<int>();
            int idx = d.friendContactIds.IndexOf(contactId);
            if (idx < 0)
            {
                d.friendContactIds.Add(contactId);
                d.friendPoints.Add(Mathf.Clamp(15 + delta, 0, 100));
            }
            else
            {
                while (d.friendPoints.Count <= idx) d.friendPoints.Add(15);
                d.friendPoints[idx] = Mathf.Clamp(d.friendPoints[idx] + delta, 0, 100);
            }
            sm.Save();
        }

        public static void AddPointsByNameMatch(string npcDisplayName, int delta)
        {
            if (string.IsNullOrEmpty(npcDisplayName)) return;
            for (int i = 0; i < Contacts.Length; i++)
            {
                if (npcDisplayName.IndexOf(Contacts[i].Name.Split(' ')[0], StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    AddPoints(Contacts[i].Id, delta);
                    return;
                }
            }
        }

        public static string GetTierLabel(int pts, bool en)
        {
            if (pts >= 70) return en ? "Close Friend (20% Off + Squad)" : "Yakın Dost (%20 İndirim + Takım)";
            if (pts >= 40) return en ? "Good Neighbor (10% Off)" : "Komşu (%10 İndirim)";
            return en ? "Acquaintance" : "Tanıdık";
        }

        /// <summary>Returns active neighborhood loyalty discount (0.80 = 20% off, 0.90 = 10% off, 1.0 = full price).</summary>
        public static float GetActiveShopDiscountMultiplier()
        {
            int maxPts = 0;
            for (int i = 0; i < Contacts.Length; i++)
            {
                int p = GetPoints(Contacts[i].Id);
                if (p > maxPts) maxPts = p;
            }
            if (maxPts >= 70) return 0.80f;
            if (maxPts >= 40) return 0.90f;
            return 1.0f;
        }

        public static string GetActiveArenaAllyName()
        {
            SaveData d = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            return d != null && !string.IsNullOrEmpty(d.activeArenaAllyName) ? d.activeArenaAllyName : null;
        }

        public bool TryMeetForCoffee(int idx, out string msg)
        {
            bool en = LocalizationService.IsEnglish;
            if (idx < 0 || idx >= Contacts.Length) { msg = ""; return false; }
            if (Time.time - _lastMeetupTime < 15f)
            {
                msg = en ? "You just met up! Wait a few seconds before the next coffee hangout." : "Az önce buluştun! Yeni buluşma için birkaç saniye bekle.";
                return false;
            }

            FriendContactDef f = Contacts[idx];
            _lastMeetupTime = Time.time;
            AddPoints(f.Id, 20);
            int pts = GetPoints(f.Id);

            float energyGain = f.Id == "fr_riza" ? 35f : 22f;
            PlayerNeedsController.Instance?.RestoreEnergy(energyGain);
            if (f.Id == "fr_haydar")
            {
                PlayerBackpackInventory.EnsureInstance()?.AddItem("friend_simit", "Sıcak Taş Fırın Simidi", "Warm Bakery Simit", 1, 24f, 18f, 5f, ConsumeAnimKind.EatFood, ShopPropVisual.Simit);
            }

            PlayerModeController pm = PlayerModeController.Instance;
            if (pm != null && pm.FootController != null)
            {
                if (pm.IsDriving) pm.TryExitVehicle();
                pm.FootController.TeleportTo(f.HangoutPos, Quaternion.identity);
                GameFeelAudio.SpawnBurst(f.HangoutPos + Vector3.up * 1.3f, new Color(0.98f, 0.44f, 0.62f), 14, 0.65f);
            }

            NeighborhoodReputation.AddReputation(15);
            GameFeelAudio.PlayCoinChime();
            msg = en
                ? $"☕ Met {f.Name} for Turkish coffee! Friendship: {pts}/100 · +{Mathf.RoundToInt(energyGain)} Energy!"
                : $"☕ {f.Name} ile çay/kahve buluştun! Dostluk: {pts}/100 · +{Mathf.RoundToInt(energyGain)} Enerji!";
            pm?.RaiseStatusMessage(msg);
            return true;
        }

        public bool TrySendGift(int idx, out string msg)
        {
            bool en = LocalizationService.IsEnglish;
            if (idx < 0 || idx >= Contacts.Length) { msg = ""; return false; }
            const int giftCost = 40;
            SaveManager sm = SaveManager.Instance;
            if (sm == null || !sm.TrySpend(giftCost))
            {
                msg = en ? $"Gift costs {giftCost} ₺!" : $"Hediye göndermek {giftCost} ₺!";
                return false;
            }
            FriendContactDef f = Contacts[idx];
            AddPoints(f.Id, 25);
            int pts = GetPoints(f.Id);
            NeighborhoodReputation.AddReputation(12);
            GameFeelAudio.PlayCoinChime();
            msg = en
                ? $"🎁 Sent a neighborhood gift to {f.Name}! Friendship: {pts}/100 ({GetTierLabel(pts, true)})"
                : $"🎁 {f.Name} için hediye gönderdin! Dostluk: {pts}/100 ({GetTierLabel(pts, false)})";
            PlayerModeController.Instance?.RaiseStatusMessage(msg);
            return true;
        }

        public bool TryInviteToSquad(int idx, out string msg)
        {
            bool en = LocalizationService.IsEnglish;
            if (idx < 0 || idx >= Contacts.Length) { msg = ""; return false; }
            FriendContactDef f = Contacts[idx];
            int pts = GetPoints(f.Id);
            if (pts < 60)
            {
                msg = en
                    ? $"Reach 60+ Friendship with {f.Name} first (currently {pts}/100)!"
                    : $"{f.Name} ile önce 60+ Dostluk kurmalısın (şu an {pts}/100)!";
                return false;
            }
            SaveManager sm = SaveManager.Instance;
            if (sm != null && sm.Data != null)
            {
                sm.Data.activeArenaAllyName = f.Name;
                sm.Save();
            }
            GameFeelAudio.PlayMilestoneFanfare();
            msg = en
                ? $"⚔️ {f.Name} joined your 4v4 Tactical Arena & Sports Squad! Look for them on your Blue Team!"
                : $"⚔️ {f.Name} artık 4v4 Taktik Arena ve Spor takımında! Mavi Tim'de seninle omuz omuza savaşacak!";
            PlayerModeController.Instance?.RaiseStatusMessage(msg);
            return true;
        }
    }
}
