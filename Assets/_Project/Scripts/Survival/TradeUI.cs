using System;
using Antjam.UI;
using UnityEngine;

namespace Antjam.Survival
{
    /// <summary>Kiwiyle takas penceresi (IMGUI). Enter: takas, Esc: kapat.</summary>
    public class TradeUI : MonoBehaviour
    {
        public bool IsOpen { get; private set; }

        KiwiTrader trader;
        Action onClose;
        string reply;

        public void Open(KiwiTrader t, Action closed)
        {
            trader = t;
            onClose = closed;
            reply = null;
            IsOpen = true;
            openedFrame = Time.frameCount;
            trader.HoldStill(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (trader != null) trader.HoldStill(false);
            onClose?.Invoke();
        }

        int openedFrame;

        void Update()
        {
            if (!IsOpen || Time.frameCount == openedFrame) return; // açan E basışı hemen kapatmasın
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E)) Close();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) DoTrade();
        }

        void DoTrade()
        {
            trader.TryTrade(out reply);
        }

        void OnGUI()
        {
            if (!IsOpen || trader == null) return;
            UIKit.Begin();
            GUI.depth = -10;
            var r = new Rect(UIKit.RefW * 0.5f - 420, 560, 840, 330);
            UIKit.PanelBox(r);
            UIKit.Rect(new Rect(r.x, r.y, 8, r.height), new Color(0.78f, 0.07f, 0.06f));

            GUI.Label(new Rect(r.x + 36, r.y + 20, r.width - 60, 40), "TAKAS", UIKit.Title);
            var it = new GUIStyle(UIKit.Label) { fontStyle = FontStyle.Italic };
            GUI.Label(new Rect(r.x + 36, r.y + 76, r.width - 60, 40), "“" + (reply ?? trader.Pitch) + "”", it);

            var big = new GUIStyle(UIKit.Center) { fontSize = 38, fontStyle = FontStyle.Bold };
            GUI.Label(new Rect(r.x, r.y + 130, r.width, 60), trader.Offer.Describe(KiwiTrader.PriceBonus), big);

            var inv = Inventory.Instance;
            if (inv != null)
                GUI.Label(new Rect(r.x, r.y + 192, r.width, 34),
                    $"Sende:  Odun {inv.Get(Resource.Wood)}   ·   Metal {inv.Get(Resource.Metal)}   ·   Kumaş {inv.Get(Resource.Fabric)}", UIKit.Center);

            bool can = inv != null && inv.Get(trader.Offer.give) >= trader.Offer.giveAmount;
            GUI.enabled = can && trader.Available;
            if (GUI.Button(new Rect(r.x + 36, r.yMax - 84, 480, 60), can ? "TAKAS ET  (Enter)" : "YETERSİZ MALZEME", UIKit.Button)) DoTrade();
            GUI.enabled = true;
            if (GUI.Button(new Rect(r.x + 536, r.yMax - 84, 268, 60), "Kapat  (Esc)", UIKit.Button)) Close();
        }
    }
}
