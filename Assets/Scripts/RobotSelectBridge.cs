using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// AR Template'in namespace'i
using UnityEngine.XR.Templates.AR;

/// <summary>
/// AR Template'in menü sistemiyle Robot UI arasında köprü kurar.
/// Bir nesneye tıklandığında (focus) eğer o nesne robot ise,
/// silme butonunun yanına "🤖 Robot Kontrol" butonu ekler.
/// Bu butona basılınca RobotUIManager o robota bağlanıp açılır.
/// 
/// KURULUM: Bu scripti sahnedeki HERHANGİ bir boş objeye ekle.
/// Geri kalan her şey otomatik.
/// </summary>
public class RobotSelectBridge : MonoBehaviour
{
    private ARTemplateMenuManager menuManager;
    private RobotUIManager uiManager;
    private XRInteractionGroup interactionGroup;

    private GameObject robotBtnObj;
    private Button robotBtn;
    private RobotController lastFocusedRobot;
    private RobotController previousRc = null; // Deselect takibi için

    private static RobotSelectBridge instance;

    void Awake()
    {
        // Eğer yanlışlıkla robot prefab'ine eklendiyse ve sahnede birden fazla çıkıyorsa,
        // sadece ilk olanı hayatta tut, diğerlerindeki bu scripti sil (Böylece buton çiftlenmez)
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;
    }

    void Start()
    {
        menuManager = FindFirstObjectByType<ARTemplateMenuManager>();
        uiManager = FindFirstObjectByType<RobotUIManager>();

        if (menuManager != null)
        {
            interactionGroup = menuManager.interactionGroup;
            CreateRobotButton();
            Debug.Log("<color=green>[RobotSelectBridge]</color> AR Template menüsüne bağlandı.");
        }
        else
        {
            Debug.LogWarning("[RobotSelectBridge] ARTemplateMenuManager bulunamadı!");
        }
    }

    void CreateRobotButton()
    {
        // Delete butonunun yanına yeni bir buton oluştur
        // Menü butonunu AR ortamından tamamen ayırıp telefon ekranına (Screen Space) koyuyoruz!
        GameObject btnCanvasObj = new GameObject("RobotSelectCanvas");
        Canvas btnCanvas = btnCanvasObj.AddComponent<Canvas>();
        btnCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        btnCanvas.sortingOrder = 20; // En üstte dursun
        
        CanvasScaler scaler = btnCanvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920); // DİKEY (PORTRAIT)
        scaler.matchWidthOrHeight = 0.5f;
        
        btnCanvasObj.AddComponent<GraphicRaycaster>();

        // Buton objesi oluştur
        robotBtnObj = new GameObject("RobotControlButton");
        robotBtnObj.transform.SetParent(btnCanvasObj.transform, false);

        RectTransform rt = robotBtnObj.AddComponent<RectTransform>();

        // Ekranın Sol Üst köşesine sabitle (Alt kısımdaki UI ile çakışmasın)
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.sizeDelta = new Vector2(300, 90);
        rt.anchoredPosition = new Vector2(40, -60); // Sol üstten biraz boşluk bırak

        // Görsel: Koyu mor-mavi gradient tarzı arka plan
        Image img = robotBtnObj.AddComponent<Image>();
        img.color = new Color(0.15f, 0.55f, 0.85f, 0.95f);

        // Buton
        robotBtn = robotBtnObj.AddComponent<Button>();
        robotBtn.onClick.AddListener(OnRobotButtonClicked);

        // Hover efekti
        ColorBlock cb = robotBtn.colors;
        cb.normalColor = new Color(0.15f, 0.55f, 0.85f, 0.95f);
        cb.highlightedColor = new Color(0.20f, 0.65f, 0.95f, 1f);
        cb.pressedColor = new Color(0.10f, 0.45f, 0.75f, 1f);
        robotBtn.colors = cb;
        robotBtn.targetGraphic = img;

        // Yazı
        GameObject txtObj = new GameObject("Text");
        txtObj.transform.SetParent(robotBtnObj.transform, false);
        RectTransform txtRt = txtObj.AddComponent<RectTransform>();
        txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
        txtRt.offsetMin = Vector2.zero; txtRt.offsetMax = Vector2.zero;

        TextMeshProUGUI txt = txtObj.AddComponent<TextMeshProUGUI>();
        txt.text = "Robot Kontrol";
        txt.fontSize = 24;
        txt.color = Color.white;
        txt.fontStyle = FontStyles.Bold;
        txt.alignment = TextAlignmentOptions.Center;

        robotBtnObj.SetActive(false);
    }

    void Update()
    {
        if (interactionGroup == null || robotBtnObj == null) return;

        var focused = interactionGroup.focusInteractable;
        RobotController rc = null;

        if (focused != null)
        {
            // Focused objenin kendisinde veya parent'larında RobotController var mı?
            rc = focused.transform.GetComponentInParent<RobotController>();
        }

        if (rc != null) lastFocusedRobot = rc;
        
        robotBtnObj.SetActive(rc != null);

        // KULLANICI ROBOTTAN BAŞKA BİR YERE / BOŞLUĞA TIKLARSA (Deselect)
        if (previousRc != null && rc == null)
        {
            // Açık olan tüm robot menülerini otomatik kapat!
            RobotUIManager[] allUIs = FindObjectsByType<RobotUIManager>(FindObjectsSortMode.None);
            foreach (var ui in allUIs)
            {
                ui.CloseUI();
            }
        }

        previousRc = rc;
    }

    void OnRobotButtonClicked()
    {
        if (lastFocusedRobot == null) return;

        // Tıklanan robotun üzerindeki UI yöneticisini al
        var targetUI = lastFocusedRobot.GetComponent<RobotUIManager>();
        if (targetUI == null) return;

        // Sahnede açık olan diğer tüm robot UI'larını kapat
        RobotUIManager[] allUIs = FindObjectsByType<RobotUIManager>(FindObjectsSortMode.None);
        foreach (var ui in allUIs)
        {
            if (ui != targetUI && ui.IsUIActive())
            {
                ui.CloseUI();
            }
        }

        targetUI.BindToRobot(lastFocusedRobot); // Güvence

        // Aç/Kapat (Toggle) işlemi
        targetUI.ToggleUI();

        Debug.Log($"<color=cyan>[RobotSelectBridge]</color> Robot menüsü tetiklendi: {lastFocusedRobot.gameObject.name}");
    }
}
