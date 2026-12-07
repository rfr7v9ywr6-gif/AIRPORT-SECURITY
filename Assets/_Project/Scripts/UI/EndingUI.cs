using UnityEngine;
using UnityEngine.UI;

namespace AirportSecurity
{
    /// <summary>
    /// エンディング（ストーリー仕様書 8）。最終作戦の勤務の結果画面を閉じると表示する。
    /// 集めた重要な証拠の数と最終作戦の結果で、完全摘発・部分摘発・捜査失敗に分かれる。最後にスタッフロールを流す。
    /// </summary>
    public class EndingUI : MonoBehaviour
    {
        [SerializeField] GameManager game;
        GameObject panel;
        Text title, body;
        RectTransform roll;
        float rollY;

        public bool IsOpen => panel.activeSelf;
        public string Body => body.text;

        void Awake()
        {
            var canvas = UIFactory.Canvas(transform, "EndingCanvas", 40).transform;
            var bg = UIFactory.Stretch(canvas, "Ending").gameObject.AddComponent<Image>();
            bg.color = new Color(0.01f, 0.015f, 0.03f, 0.97f);
            panel = bg.gameObject;
            var top = new Vector2(0.5f, 1f);
            title = UIFactory.Label(panel.transform, "Title", "", 58, TextAnchor.MiddleCenter, top, new Vector2(0, -110), new Vector2(1700, 90));
            body = UIFactory.Label(panel.transform, "Body", "", 25, TextAnchor.UpperCenter, top, new Vector2(0, -190), new Vector2(1300, 470), top);
            body.horizontalOverflow = HorizontalWrapMode.Wrap; body.lineSpacing = 1.3f;
            var mask = UIFactory.Rect(panel.transform, "RollMask", new Vector2(0.5f, 0f), new Vector2(0, 150), new Vector2(1100, 260), new Vector2(0.5f, 0f));
            mask.gameObject.AddComponent<RectMask2D>();
            var t = UIFactory.Label(mask, "Roll", Credits, 24, TextAnchor.UpperCenter, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1100, 2100), new Vector2(0.5f, 1f));
            t.color = UIFactory.Muted; t.lineSpacing = 1.35f;
            roll = t.rectTransform;
            UIFactory.Button(panel.transform, "EndingContinue", "業務を続ける", new Vector2(0.5f, 0f), new Vector2(-220, 50), new Vector2(400, 66), () => Close(false));
            UIFactory.Button(panel.transform, "EndingTitle", "タイトルへ", new Vector2(0.5f, 0f), new Vector2(220, 50), new Vector2(400, 66), () => Close(true));
            panel.SetActive(false);
        }

        const string Credits =
            "AIRPORT SECURITY\n" + StoryCatalog.OperationName + "\n\n― STAFF ―\n\n企画・ゲームデザイン\nあなた\n\n検査システム・物理検査\nX線検査装置 AS-1000\n\n捜査協力\n警察 組織犯罪対策本部\n薬物対策課\n\n空港警備\n第1税関・保安検査場のみなさん\n\nSPECIAL THANKS\nこの空港を利用したすべての乗客\n\n― 3D MODELS ―\n(CC BY 4.0 / via Fab)\n「Office Chair」 by crow\n「Pothos Potted Plant」 by AllQuad\n「High Definition Television/Computer Monitor」 by Glowbox3D\n「Lighting Fixture - 3D Recessed Light」 by marc sawyer\n「American Style Outdoor Metal Trash Can」 by AJ STUDIO\n「Steamer Suitcase」 by Krag Studio\n「Office Suitcase」 by Weighted Normal\n「Low poly suitcase prop pack」 by Lizard3D\n\n(Fab Standard License)\n「Waiting Chair」 by creativeBeast\n「Mechanical Keyboard」 by KAHYIO\n\n※ 登場する人物・団体・便名・地名はすべて架空のものです。\n\nThank you for playing.";

        void Update()
        {
            var st = StoryManager.Instance;
            if (!panel.activeSelf && st != null && !string.IsNullOrEmpty(st.PendingEnding) && game.State == GameState.Playing) Open(st.PendingEnding);
            if (!panel.activeSelf) return;
            rollY += Time.unscaledDeltaTime * 32f;
            if (rollY > 1900f) rollY = -260f; // 素材のクレジットを追加した分だけ長く流す
            roll.anchoredPosition = new Vector2(0, rollY);
        }

        public void Open(string ending)
        {
            var st = StoryManager.Instance;
            if (st != null) st.PendingEnding = null;
            var d = ProgressManager.Instance != null ? ProgressManager.Instance.Data : null;
            int keys = EvidenceManager.Instance != null ? EvidenceManager.Instance.KeyCollected : 0;
            int targets = d == null ? 0 : new[] { "FINAL-1", "FINAL-2", "FINAL-3" } is var ids ? System.Array.FindAll(ids, id => d.Case(id)?.state == 1).Length : 0;
            bool boss = d != null && d.Case("FINAL-BOSS")?.state == 1;
            title.text = ending switch
            {
                "COMPLETE" => "<color=#FFD34D>COMPLETE ENDING　完全摘発</color>",
                "PARTIAL" => "<color=#66D1FF>PARTIAL ENDING　部分摘発</color>",
                _ => "<color=#FF9070>FAILURE ENDING　捜査失敗</color>",
            };
            string story = ending switch
            {
                "COMPLETE" => "最終作戦は成功した。組織の幹部「カラス」と運び屋たちは確保され、押収した記録から BLACK NETWORK の全体像が明らかになった。\n各国の警察が一斉に動き、密輸のルートは断たれた。あなたが積み重ねた一つ一つの検査と記録が、決定的な証拠になった。",
                "PARTIAL" => "最終作戦で組織の一部を摘発した。しかし、いくつかの重要な証拠が足りず、組織の全体像はまだ見えていない。\n捜査は続く。あなたの記録は、次の捜査の出発点として警察に引き継がれた。",
                _ => "最終作戦は思うような結果にならなかった。重要な人物の一部を取り逃がし、証拠も足りず、捜査は継続できない状態になった。\nそれでも、あなたが守った多くの乗客の安全は確かなものだ。次の勤務で、もう一度目を凝らそう。",
            };
            body.text = $"{story}\n\n<color=#9FB0C0>重要な証拠　{keys} / {StoryCatalog.KeyEvidenceCount}　　確保した運び屋　{targets} / 3　　「カラス」　{(boss ? "確保" : "取り逃がし")}</color>";
            rollY = -260f;
            panel.SetActive(true);
            AudioManager.Play(Sfx.ShiftEnd, 0.9f);
            game.SetState(GameState.Ending);
        }

        public void Close(bool toTitle)
        {
            AudioManager.Play(Sfx.UiClick);
            panel.SetActive(false);
            if (toTitle) game.ReturnToTitle();
            else game.SetState(GameState.Playing);
        }
    }
}
