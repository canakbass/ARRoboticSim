using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class RobotUIManager : MonoBehaviour
{
    private RobotController robot;
    private GameObject canvasObj;
    private GameObject mainUIContainer;
    
    // Paneller
    private GameObject sidebar;
    private GameObject contentArea;
    private GameObject homePanel, fkPanel, ikPanel, workspacePanel, taskPanel;
    private List<GameObject> allPanels = new List<GameObject>();

    // UI Elemanları
    private TextMeshProUGUI posText;
    private Slider[] fkSliders = new Slider[6];
    private TMP_InputField ikX, ikY, ikZ;
    private TextMeshProUGUI ikErrorText;
    
    // Çalışma Uzayı
    private TMP_InputField wsStepInput;
    private TextMeshProUGUI wsResultText;
    private ParticleSystem wsParticleSystem;
    private Transform wsBaseTransform;
    
    // Koordinat oto-tespit sistemi
    private int coordConversion = -1; // -1 = henüz tespit edilmedi
    
    // Görev Yöneticisi
    private List<RobotController.RobotTask> currentTasks = new List<RobotController.RobotTask>();
    private GameObject taskContainer; // taskListText yerine ScrollView Container'ı
    private TextMeshProUGUI taskStatusText;
    private GameObject emergencyAlertPanel;
    private TextMeshProUGUI emergencyAlertText;
    
    // Ters Kinematik Sonuç Paneli
    private TextMeshProUGUI ikResultText;
    
    // Renk Paleti (RoboMesh Klonu)
    private Color bgColor = new Color(0.04f, 0.07f, 0.12f, 0f); // AR için tamamen saydam ana arkaplan
    private Color sidebarColor = new Color(0.06f, 0.09f, 0.15f, 0.4f); // ŞEFFAF Laci
    private Color panelColor = new Color(0.08f, 0.12f, 0.18f, 0.5f); // ŞEFFAF İçerik paneli
    private Color accentBlue = new Color(0.2f, 0.7f, 1f, 1f); 
    private Color textNormal = new Color(0.8f, 0.85f, 0.9f, 1f);
    private Color buttonNormal = new Color(0.12f, 0.18f, 0.28f, 0.8f);

    private void Start()
    {
        if (canvasObj != null) return; // Zaten Build edilmiş

        robot = GetComponent<RobotController>();
        if (robot == null) robot = FindFirstObjectByType<RobotController>();

        BuildUI();
        
        // BAŞLANGIÇTA GİZLİ OLMASI İÇİN canvasObj'yi KAPAT!
        if (canvasObj != null)
        {
            canvasObj.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (canvasObj != null) Destroy(canvasObj);
    }

    private void Update()
    {
        if (mainUIContainer != null && mainUIContainer.activeSelf && posText != null && robot != null)
        {
            Vector3 pos = robot.GetCurrentEndEffectorPosition();
            posText.text = $"X: {(pos.x * 1000f):F1} mm\nY: {(pos.y * 1000f):F1} mm\nZ: {(pos.z * 1000f):F1} mm";
        }
    }

    public void ToggleUI()
    {
        this.enabled = true; // Update fonksiyonunun çalışması için aktif et
        
        if (canvasObj == null)
        {
            Start(); // UI oluşturulmamışsa hemen oluştur
        }

        if (canvasObj != null)
        {
            canvasObj.SetActive(!canvasObj.activeSelf);
            Debug.Log($"<color=yellow>[RobotUIManager]</color> UI Toggled. Yeni Durum: {canvasObj.activeSelf}");
            
            // Eğer açıldıysa IK değerlerini güncelle
            if (canvasObj.activeSelf && robot != null && ikPanel != null && ikPanel.activeSelf)
            {
                // IK update metodu silinmişti, şimdilik boş bırakıyoruz
            }
        }
    }

    public void CloseUI()
    {
        if (canvasObj != null && canvasObj.activeSelf)
        {
            canvasObj.SetActive(false);
            Debug.Log($"<color=yellow>[RobotUIManager]</color> UI Kapatıldı (Deselect).");
        }
    }

    public bool IsUIActive()
    {
        return canvasObj != null && canvasObj.activeSelf;
    }

    public void BindToRobot(RobotController newRobot)
    {
        if (newRobot == null || newRobot == robot) return;
        robot = newRobot;
        coordConversion = -1;
        
        wsBaseTransform = robot.transform.Find("base_link");
        if (wsBaseTransform == null) wsBaseTransform = robot.transform;
        
        if (wsParticleSystem != null)
        {
            wsParticleSystem.transform.SetParent(wsBaseTransform, false);
            wsParticleSystem.transform.localPosition = Vector3.zero;
            wsParticleSystem.transform.localRotation = Quaternion.identity;
        }
    }

    private void BuildUI()
    {
        // 1. Canvas Oluştur
        if (canvasObj != null) Destroy(canvasObj);
        allPanels.Clear(); // ÖNCEKİ PANELLERİ LİSTEDEN TEMİZLE! Üst üste binme sorunu buydu!

        canvasObj = new GameObject($"RoboMesh_Canvas_{gameObject.GetInstanceID()}");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920); // DİKEY (PORTRAIT) MOD İÇİN
        scaler.matchWidthOrHeight = 0.5f;
        
        canvasObj.AddComponent<GraphicRaycaster>();

        // EventSystem (Yoksa)
        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        // 2. Ana Konteyner (Alt %60, Transparan)
        mainUIContainer = new GameObject("MainUIContainer");
        mainUIContainer.transform.SetParent(canvasObj.transform, false);
        RectTransform mainRt = mainUIContainer.AddComponent<RectTransform>();
        mainRt.anchorMin = new Vector2(0f, 0f); // Sol alt
        mainRt.anchorMax = new Vector2(1f, 0.60f); // Sağ, Ekranın %60 yüksekliği
        mainRt.offsetMin = Vector2.zero;
        mainRt.offsetMax = Vector2.zero;
        
        Image mainBg = mainUIContainer.AddComponent<Image>();
        mainBg.color = bgColor;

        // HORIZONTAL LAYOUT GROUP KULLANMIYORUZ! (Sıkışma sorununu yaratan oydu)
        // Bunun yerine Yüzdelik (Anchor) kullanacağız.

        // 3. Sol Menü (Sidebar) - Alt bölümün Sol %35'i
        sidebar = new GameObject("Sidebar");
        sidebar.transform.SetParent(mainUIContainer.transform, false);
        RectTransform sidebarRt = sidebar.AddComponent<RectTransform>();
        sidebarRt.anchorMin = new Vector2(0f, 0f); 
        sidebarRt.anchorMax = new Vector2(0.35f, 1f); // %35 genişlik
        sidebarRt.offsetMin = Vector2.zero;
        sidebarRt.offsetMax = Vector2.zero;

        Image sbImg = sidebar.AddComponent<Image>();
        sbImg.color = sidebarColor;

        VerticalLayoutGroup sidebarVLG = sidebar.AddComponent<VerticalLayoutGroup>();
        sidebarVLG.spacing = 20;
        sidebarVLG.padding = new RectOffset(20, 20, 40, 40);
        sidebarVLG.childControlWidth = true;
        sidebarVLG.childForceExpandHeight = false;

        // Başlık
        CreateText("AR Robotic Sim", sidebar.transform, 36, accentBlue, FontStyles.Bold);

        // Ayırıcı
        GameObject separator = new GameObject("Separator");
        separator.transform.SetParent(sidebar.transform, false);
        LayoutElement sepLe = separator.AddComponent<LayoutElement>();
        sepLe.minHeight = 2;
        Image sepImg = separator.AddComponent<Image>();
        sepImg.color = new Color(1, 1, 1, 0.1f);

        // Menü Butonları
        CreateMenuButton("Ana Kokpit", sidebar.transform, () => SwitchPanel(homePanel));
        CreateMenuButton("Görev Yöneticisi", sidebar.transform, () => SwitchPanel(taskPanel));
        CreateMenuButton("İleri Kinematik Analizi", sidebar.transform, () => SwitchPanel(fkPanel));
        CreateMenuButton("Ters Kinematik Analizi", sidebar.transform, () => SwitchPanel(ikPanel));
        CreateMenuButton("Çalışma Uzayı Analizi", sidebar.transform, () => SwitchPanel(workspacePanel));

        // Boşluk bırak
        GameObject spacer = new GameObject("Spacer");
        spacer.transform.SetParent(sidebar.transform, false);
        LayoutElement spacerLe = spacer.AddComponent<LayoutElement>();
        spacerLe.flexibleHeight = 1; // Tüm boşluğu doldur

        // Sisteme Sıfırlama Butonu
        Button resetBtn = CreateButton("Sistemi Sıfırla", sidebar.transform, () => {
            if (robot != null)
            {
                robot.ResetEmergencyStop();
                robot.SnapToHomePosition();
            }
        }, new Color(0.8f, 0.2f, 0.2f));
        resetBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 50);

        // 4. İçerik Alanı - Alt bölümün Sağ %65'i
        contentArea = new GameObject("ContentArea");
        contentArea.transform.SetParent(mainUIContainer.transform, false);
        RectTransform contentRt = contentArea.AddComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0.35f, 0f); // Sidebar'ın bittiği yer
        contentRt.anchorMax = new Vector2(1f, 1f); // Kalan %65
        contentRt.offsetMin = Vector2.zero;
        contentRt.offsetMax = Vector2.zero;

        Image contentImg = contentArea.AddComponent<Image>();
        contentImg.color = panelColor;

        VerticalLayoutGroup contentVLG = contentArea.AddComponent<VerticalLayoutGroup>();
        contentVLG.spacing = 15;
        contentVLG.padding = new RectOffset(30, 30, 40, 40);
        contentVLG.childControlWidth = true;
        contentVLG.childForceExpandHeight = false;

        CreateHomePanel();
        CreateTaskPanel();
        CreateFKPanel();
        CreateIKPanel();
        CreateWorkspacePanel();

        // Başlangıçta Ana Kokpit açık olsun
        SwitchPanel(homePanel);
    }

    private void CreateHomePanel()
    {
        homePanel = new GameObject("HomePanel");
        homePanel.transform.SetParent(contentArea.transform, false);
        homePanel.AddComponent<RectTransform>();
        VerticalLayoutGroup vlg = homePanel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 30; vlg.childControlWidth = true; vlg.childForceExpandHeight = false;
        allPanels.Add(homePanel);

        CreateText("Ana Kokpit", homePanel.transform, 36, Color.white, FontStyles.Bold);
        posText = CreateText("X: 0.0 mm\nY: 0.0 mm\nZ: 0.0 mm", homePanel.transform, 28, accentBlue);
        posText.alignment = TextAlignmentOptions.Left;

        CreateButton("Home (Sıfırla)", homePanel.transform, () => {
            if (robot != null) robot.GoToHomePosition();
        }, buttonNormal);

        CreateButton("Acil Stop", homePanel.transform, () => {
            if (robot != null) robot.TriggerEmergencyStop("Kullanıcı tarafından durduruldu.");
        }, new Color(0.8f, 0.2f, 0.2f));
    }

    private void CreateTaskPanel()
    {
        taskPanel = new GameObject("TaskPanel");
        taskPanel.transform.SetParent(contentArea.transform, false);
        taskPanel.AddComponent<RectTransform>();
        VerticalLayoutGroup vlg = taskPanel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 15; vlg.childControlWidth = true; vlg.childForceExpandHeight = false;
        allPanels.Add(taskPanel);

        CreateText("Görev Yöneticisi", taskPanel.transform, 36, Color.white, FontStyles.Bold);
        
        taskStatusText = CreateText("Durum: Bekliyor", taskPanel.transform, 24, accentBlue);
        
        // Scroll View Yapısı
        GameObject scrollView = new GameObject("TaskScrollView");
        scrollView.transform.SetParent(taskPanel.transform, false);
        RectTransform svRt = scrollView.AddComponent<RectTransform>();
        svRt.sizeDelta = new Vector2(0, 400); // 400 piksel yükseklik
        UnityEngine.UI.ScrollRect scrollRect = scrollView.AddComponent<UnityEngine.UI.ScrollRect>();
        scrollRect.horizontal = false; scrollRect.vertical = true;
        
        GameObject viewport = new GameObject("Viewport");
        viewport.transform.SetParent(scrollView.transform, false);
        RectTransform vpRt = viewport.AddComponent<RectTransform>();
        vpRt.anchorMin = Vector2.zero; vpRt.anchorMax = Vector2.one;
        vpRt.sizeDelta = Vector2.zero;
        viewport.AddComponent<UnityEngine.UI.RectMask2D>();
        
        taskContainer = new GameObject("Content");
        taskContainer.transform.SetParent(viewport.transform, false);
        RectTransform contentRt = taskContainer.AddComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0, 1); contentRt.anchorMax = new Vector2(1, 1);
        contentRt.pivot = new Vector2(0.5f, 1);
        
        VerticalLayoutGroup vlgContent = taskContainer.AddComponent<VerticalLayoutGroup>();
        vlgContent.childControlHeight = false; vlgContent.childControlWidth = true;
        vlgContent.childForceExpandHeight = false; vlgContent.spacing = 5;
        
        UnityEngine.UI.ContentSizeFitter csf = taskContainer.AddComponent<UnityEngine.UI.ContentSizeFitter>();
        csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        
        scrollRect.viewport = vpRt;
        scrollRect.content = contentRt;

        // Komut Ekleme Butonları
        CreateButton("+ Git (Mevcut Konum)", taskPanel.transform, () => {
            if (robot == null) return;
            float[] currentAngles = new float[6];
            for (int i = 0; i < 6; i++) {
                if (robot.joints[i] != null) currentAngles[i] = robot.joints[i].xDrive.target * Mathf.Deg2Rad;
            }
            currentTasks.Add(new RobotController.RobotTask { type = RobotController.RobotTaskType.MoveTo, targetAnglesRad = currentAngles });
            RefreshTaskListUI();
        }, buttonNormal);

        CreateButton("+ Bekle (2 sn)", taskPanel.transform, () => {
            currentTasks.Add(new RobotController.RobotTask { type = RobotController.RobotTaskType.Wait, waitTime = 2.0f });
            RefreshTaskListUI();
        }, buttonNormal);

        CreateButton("+ Tut (Gripper Kapat)", taskPanel.transform, () => {
            currentTasks.Add(new RobotController.RobotTask { type = RobotController.RobotTaskType.Pick });
            RefreshTaskListUI();
        }, buttonNormal);

        CreateButton("+ Bırak (Gripper Aç)", taskPanel.transform, () => {
            currentTasks.Add(new RobotController.RobotTask { type = RobotController.RobotTaskType.Place });
            RefreshTaskListUI();
        }, buttonNormal);

        // Oynatma ve Temizleme
        CreateButton("GÖREVİ ÇALIŞTIR", taskPanel.transform, () => {
            if (robot != null && currentTasks.Count > 0) robot.ExecuteTaskSequence(currentTasks);
        }, new Color(0.2f, 0.7f, 0.3f));

        CreateButton("Listeyi Temizle", taskPanel.transform, () => {
            currentTasks.Clear();
            RefreshTaskListUI();
        }, new Color(0.7f, 0.2f, 0.2f));
    }

    private void RefreshTaskListUI()
    {
        // Container içindeki eski satırları temizle
        foreach (Transform child in taskContainer.transform)
        {
            Destroy(child.gameObject);
        }

        if (currentTasks.Count == 0)
        {
            CreateText("Görev Listesi Boş", taskContainer.transform, 22, textNormal).alignment = TextAlignmentOptions.Center;
            return;
        }

        for (int i = 0; i < currentTasks.Count; i++)
        {
            int index = i; // Closure için
            var t = currentTasks[i];
            
            // Satır Konteyneri
            GameObject row = new GameObject("TaskRow_" + i);
            row.transform.SetParent(taskContainer.transform, false);
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = false; hlg.childForceExpandWidth = false;
            hlg.spacing = 10;
            LayoutElement rowLe = row.AddComponent<LayoutElement>();
            rowLe.minHeight = 40;

            // Metin
            string listStr = "";
            if (t.type == RobotController.RobotTaskType.MoveTo) listStr = $"{i + 1}. Git (Açısal Hedef)";
            else if (t.type == RobotController.RobotTaskType.Wait) listStr = $"{i + 1}. Bekle ({t.waitTime} sn)";
            else if (t.type == RobotController.RobotTaskType.Pick) listStr = $"{i + 1}. Tut";
            else if (t.type == RobotController.RobotTaskType.Place) listStr = $"{i + 1}. Bırak";

            TextMeshProUGUI txt = CreateText(listStr, row.transform, 22, textNormal);
            txt.alignment = TextAlignmentOptions.Left;
            LayoutElement txtLe = txt.gameObject.AddComponent<LayoutElement>();
            txtLe.flexibleWidth = 1; // Genişleyebildiği kadar genişlesin

            // Kopyala Butonu
            Button copyBtn = CreateButton("Kopyala", row.transform, () => {
                RobotController.RobotTask newTask = new RobotController.RobotTask();
                newTask.type = currentTasks[index].type;
                newTask.waitTime = currentTasks[index].waitTime;
                if (currentTasks[index].targetAnglesRad != null)
                {
                    newTask.targetAnglesRad = new float[6];
                    System.Array.Copy(currentTasks[index].targetAnglesRad, newTask.targetAnglesRad, 6);
                }
                currentTasks.Insert(index + 1, newTask);
                RefreshTaskListUI();
            }, new Color(0.2f, 0.4f, 0.8f));
            copyBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 16;
            copyBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(100, 35);

            // Sil Butonu
            Button delBtn = CreateButton("Sil", row.transform, () => {
                currentTasks.RemoveAt(index);
                RefreshTaskListUI();
            }, new Color(0.8f, 0.2f, 0.2f));
            delBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 16;
            delBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(80, 35);
        }
    }

    public void UpdateTaskStatus(string status)
    {
        if (taskStatusText != null) taskStatusText.text = "Durum: " + status;
    }

    public void ForceShowUI()
    {
        if (canvasObj != null && !canvasObj.activeSelf)
        {
            canvasObj.SetActive(true);
        }
    }

    public void ShowEmergencyAlert(string reason)
    {
        // UI Popup kaldırıldı. RobotController içindeki renk değişimi kullanılacak.
    }

    private void CreateFKPanel()
    {
        fkPanel = new GameObject("FKPanel");
        fkPanel.transform.SetParent(contentArea.transform, false);
        fkPanel.AddComponent<RectTransform>();
        VerticalLayoutGroup vlg = fkPanel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 15; vlg.childControlWidth = true; vlg.childForceExpandHeight = false;
        allPanels.Add(fkPanel);

        CreateText("Eklem Kontrolü", fkPanel.transform, 32, Color.white, FontStyles.Bold);

        float[] mins = { -180, -130, -145, -270, -115, -270 };
        float[] maxs = {  180, 147.5f, 145,  270,  140,  270 };

        for (int i = 0; i < 6; i++)
        {
            int index = i;
            GameObject row = new GameObject($"J{i+1}_Row");
            row.transform.SetParent(fkPanel.transform, false);
            row.AddComponent<LayoutElement>().minHeight = 45;
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10; 
            hlg.childControlWidth = false; 
            hlg.childControlHeight = false; 
            hlg.childAlignment = TextAnchor.MiddleCenter;

            TextMeshProUGUI label = CreateText($"J{i+1}", row.transform, 22, accentBlue, FontStyles.Bold);
            label.GetComponent<RectTransform>().sizeDelta = new Vector2(45, 40);

            // Slider Objesi
            GameObject sliderObj = new GameObject("Slider");
            sliderObj.transform.SetParent(row.transform, false);
            RectTransform sliderRt = sliderObj.AddComponent<RectTransform>();
            sliderRt.sizeDelta = new Vector2(280, 30);
            Slider slider = sliderObj.AddComponent<Slider>();

            GameObject bg = new GameObject("Background");
            bg.transform.SetParent(sliderObj.transform, false);
            StretchRect(bg.AddComponent<RectTransform>());
            bg.AddComponent<Image>().color = new Color(0.15f, 0.15f, 0.2f);

            GameObject fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderObj.transform, false);
            StretchRect(fillArea.AddComponent<RectTransform>());

            GameObject fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            StretchRect(fill.AddComponent<RectTransform>());
            fill.AddComponent<Image>().color = accentBlue;

            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.minValue = mins[i];
            slider.maxValue = maxs[i];

            TextMeshProUGUI valText = CreateText("0°", row.transform, 20, textNormal);
            valText.GetComponent<RectTransform>().sizeDelta = new Vector2(70, 40);

            slider.onValueChanged.AddListener((val) => {
                valText.text = $"{val:F0}°";
                OnFKSliderChanged();
            });

            fkSliders[i] = slider;
        }
    }

    private void OnFKSliderChanged()
    {
        if (robot == null) return;
        float[] angles = new float[6];
        for (int i = 0; i < 6; i++) angles[i] = fkSliders[i].value;
        robot.MoveToAnglesSmoothDeg(angles, 0.5f, 10);
    }

    private void CreateIKPanel()
    {
        ikPanel = new GameObject("IKPanel");
        ikPanel.transform.SetParent(contentArea.transform, false);
        ikPanel.AddComponent<RectTransform>();
        VerticalLayoutGroup vlg = ikPanel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 15; vlg.childControlWidth = true; vlg.childForceExpandHeight = false;
        allPanels.Add(ikPanel);

        CreateText("Ters Kinematik Analizi", ikPanel.transform, 32, Color.white, FontStyles.Bold);

        ikX = CreateInputField("X Koordinatı (mm)", ikPanel.transform);
        ikY = CreateInputField("Y Koordinatı (mm)", ikPanel.transform);
        ikZ = CreateInputField("Z Koordinatı (mm)", ikPanel.transform);

        ikErrorText = CreateText("", ikPanel.transform, 22, new Color(0.9f, 0.3f, 0.3f));

        CreateButton("Hesapla ve Git", ikPanel.transform, () => {
            if (robot == null) return;
            if (float.TryParse(ikX.text, out float x) && float.TryParse(ikY.text, out float y) && float.TryParse(ikZ.text, out float z))
            {
                ikErrorText.text = "Hesaplanıyor...";
                ikErrorText.color = textNormal;
                
                Vector3 targetPos = new Vector3(x / 1000f, y / 1000f, z / 1000f);
                
                // IK çöz ve sonuçları göster
                float[] currentAnglesRad = new float[6];
                for (int i = 0; i < 6; i++)
                {
                    if (robot.joints[i] != null)
                        currentAnglesRad[i] = robot.joints[i].xDrive.target * Mathf.Deg2Rad;
                }
                
                KinematicsEngine ik = new KinematicsEngine();
                if (ik.InverseKinematics(targetPos, Vector3.zero, currentAnglesRad, out float[] solutionRad))
                {
                    robot.MoveToIKTarget(targetPos, Vector3.zero, 1.5f, 50);
                    
                    ikErrorText.text = "Çözüm Bulundu!";
                    ikErrorText.color = new Color(0.3f, 0.9f, 0.3f);
                    
                    // Eklem açılarını göster
                    string angles = "Eklem Açıları (derece):\n";
                    for (int i = 0; i < 6; i++)
                    {
                        angles += $"  J{i+1}: {solutionRad[i] * Mathf.Rad2Deg:F1}°";
                        if (i < 5) angles += "\n";
                    }
                    ikResultText.text = angles;
                }
                else
                {
                    ikErrorText.text = "Hedefe ulaşılamadı! Çalışma alanı dışında.";
                    ikErrorText.color = new Color(0.9f, 0.3f, 0.3f);
                    ikResultText.text = "";
                }
            }
            else
            {
                ikErrorText.text = "Lütfen geçerli sayılar girin!";
                ikErrorText.color = new Color(0.9f, 0.3f, 0.3f);
            }
        }, accentBlue);
        
        // Sonuç Paneli - Eklem Açıları
        GameObject resultBox = new GameObject("IKResultBox");
        resultBox.transform.SetParent(ikPanel.transform, false);
        LayoutElement rle = resultBox.AddComponent<LayoutElement>();
        rle.minHeight = 120;
        Image rImg = resultBox.AddComponent<Image>();
        rImg.color = new Color(0.06f, 0.1f, 0.16f, 0.8f);
        
        ikResultText = CreateText("", resultBox.transform, 20, accentBlue);
        ikResultText.alignment = TextAlignmentOptions.TopLeft;
        RectTransform ikResRt = ikResultText.GetComponent<RectTransform>();
        StretchRect(ikResRt);
        ikResRt.offsetMin = new Vector2(15, 10);
        ikResRt.offsetMax = new Vector2(-15, -10);
    }

    private void CreateWorkspacePanel()
    {
        workspacePanel = new GameObject("WorkspacePanel");
        workspacePanel.transform.SetParent(contentArea.transform, false);
        workspacePanel.AddComponent<RectTransform>();
        VerticalLayoutGroup vlg = workspacePanel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 20; vlg.childControlWidth = true; vlg.childForceExpandHeight = false;
        allPanels.Add(workspacePanel);

        CreateText("Çalışma Uzayı Analizi", workspacePanel.transform, 32, Color.white, FontStyles.Bold);
        wsStepInput = CreateInputField("Adım Derecesi (Örn: 15)", workspacePanel.transform);
        wsResultText = CreateText("Analiz Bekleniyor...", workspacePanel.transform, 24, textNormal);

        CreateButton("Analizi Başlat", workspacePanel.transform, () => {
            if (robot == null) return;
            float step = 15f;
            if (float.TryParse(wsStepInput.text, out float s)) step = s;
            if (step < 8f) step = 8f;
            
            wsResultText.text = "Taranıyor...";
            robot.StartWorkspaceAnalysis(step, (points, isDone) => {
                DrawParticleCloud(points);
                wsResultText.text = $"Analiz İstatistikleri:\nNokta Sayısı: {points.Count}\nDurum: {(isDone ? "TAMAMLANDI" : "Taranıyor...")}";
            });
        }, accentBlue);

        GameObject psObj = new GameObject("Workspace_Particles");
        
        wsBaseTransform = robot != null ? robot.transform.Find("base_link") : null;
        if (wsBaseTransform == null && robot != null) wsBaseTransform = robot.transform;

        if (wsBaseTransform != null) psObj.transform.SetParent(wsBaseTransform, false);
        psObj.transform.localPosition = Vector3.zero;
        psObj.transform.localRotation = Quaternion.identity;

        wsParticleSystem = psObj.AddComponent<ParticleSystem>();
        
        ParticleSystemRenderer psr = psObj.GetComponent<ParticleSystemRenderer>();
        Material particleMat = new Material(Shader.Find("Legacy Shaders/Particles/Alpha Blended"));
        particleMat.mainTexture = CreateCircleTexture(32);
        psr.material = particleMat;

        var main = wsParticleSystem.main; 
        main.loop = false; 
        main.playOnAwake = false;
        main.maxParticles = 100000;
        main.startSize = 0.01f; 
        main.startColor = new Color(1f, 0.2f, 0f, 0.8f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local; 
        var em = wsParticleSystem.emission; em.enabled = false; 

        // Toggle: İzi Göster / Gizle
        bool wsVisible = true;
        Button toggleBtn = null;
        toggleBtn = CreateButton("İzi Gizle", workspacePanel.transform, () => {
            wsVisible = !wsVisible;
            psObj.SetActive(wsVisible);
            if (toggleBtn != null)
            {
                TextMeshProUGUI btnText = toggleBtn.GetComponentInChildren<TextMeshProUGUI>();
                if (btnText != null) btnText.text = wsVisible ? "İzi Gizle" : "İzi Göster";
            }
        }, buttonNormal);
        
        CreateButton("İzi Sil", workspacePanel.transform, () => {
            if (wsParticleSystem != null) wsParticleSystem.Clear();
            wsResultText.text = "Analiz Bekleniyor...";
        }, new Color(0.7f, 0.2f, 0.2f));
    }

    private void DetectCoordinateConversion()
    {
        if (robot == null || robot.joints[5] == null || wsBaseTransform == null)
        {
            coordConversion = 0;
            return;
        }

        Vector3 fk = robot.GetCurrentEndEffectorPosition();
        Vector3 j6Local = wsBaseTransform.InverseTransformPoint(robot.joints[5].transform.position);

        Vector3[] candidates = {
            fk,                                         
            new Vector3(-fk.y, fk.z, fk.x),             
            new Vector3(fk.x, fk.z, fk.y),              
            new Vector3(fk.x, fk.z, -fk.y),             
            new Vector3(fk.y, fk.z, -fk.x),             
            new Vector3(-fk.x, fk.z, -fk.y),            
        };

        float bestDist = float.MaxValue;
        for (int i = 0; i < candidates.Length; i++)
        {
            float dist = (candidates[i] - j6Local).sqrMagnitude;
            if (dist < bestDist)
            {
                bestDist = dist;
                coordConversion = i;
            }
        }
    }

    private Vector3 ConvertFKToLocal(Vector3 fk)
    {
        switch (coordConversion)
        {
            case 1: return new Vector3(-fk.y, fk.z, fk.x);
            case 2: return new Vector3(fk.x, fk.z, fk.y);
            case 3: return new Vector3(fk.x, fk.z, -fk.y);
            case 4: return new Vector3(fk.y, fk.z, -fk.x);
            case 5: return new Vector3(-fk.x, fk.z, -fk.y);
            default: return fk;
        }
    }

    private void DrawParticleCloud(List<Vector3> points)
    {
        if (coordConversion < 0) DetectCoordinateConversion();

        wsParticleSystem.Clear();
        ParticleSystem.Particle[] particles = new ParticleSystem.Particle[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            particles[i].position = ConvertFKToLocal(points[i]);
            particles[i].startSize = 0.01f; 
            
            float dist = points[i].magnitude;
            particles[i].startColor = Color.Lerp(new Color(1f, 0.1f, 0f), new Color(1f, 0.9f, 0f), dist / 1.2f);
        }
        wsParticleSystem.SetParticles(particles, points.Count);
    }



    // --- Yardımcı Metodlar ---

    private void SwitchPanel(GameObject targetPanel)
    {
        foreach (var p in allPanels) 
        {
            if (p != null) p.SetActive(false);
        }
        
        if (targetPanel != null) targetPanel.SetActive(true);
    }

    private GameObject CreatePanelContainer(string name, float width, Color bgColor)
    {
        GameObject panel = new GameObject(name);
        panel.transform.SetParent(mainUIContainer.transform, false);
        LayoutElement le = panel.AddComponent<LayoutElement>();
        le.preferredWidth = width;
        Image img = panel.AddComponent<Image>();
        img.color = bgColor;
        
        VerticalLayoutGroup vlg = panel.AddComponent<VerticalLayoutGroup>();
        vlg.childControlWidth = true;
        vlg.childForceExpandHeight = false;
        
        return panel;
    }

    private TextMeshProUGUI CreateText(string text, Transform parent, int fontSize, Color color, FontStyles style = FontStyles.Normal)
    {
        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.color = color;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        return tmp;
    }

    private Button CreateMenuButton(string text, Transform parent, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject("MenuButton");
        btnObj.transform.SetParent(parent, false);
        LayoutElement le = btnObj.AddComponent<LayoutElement>();
        le.minHeight = 70; // Buton boyutu mobilde parmak için büyütüldü

        Button btn = btnObj.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        TextMeshProUGUI tmp = CreateText(text, btnObj.transform, 24, textNormal); // Yazı boyutu büyütüldü
        tmp.alignment = TextAlignmentOptions.Left;
        
        RectTransform rt = tmp.GetComponent<RectTransform>();
        StretchRect(rt);
        rt.offsetMin = new Vector2(30, 0); // Soldan padding

        return btn;
    }

    private Button CreateButton(string text, Transform parent, UnityEngine.Events.UnityAction onClick, Color bgColor)
    {
        GameObject btnObj = new GameObject("Button");
        btnObj.transform.SetParent(parent, false);
        LayoutElement le = btnObj.AddComponent<LayoutElement>();
        le.minHeight = 70;

        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;

        Button btn = btnObj.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        CreateText(text, btnObj.transform, 26, Color.white, FontStyles.Bold);

        return btn;
    }

    private TMP_InputField CreateInputField(string placeholderText, Transform parent)
    {
        GameObject inputObj = new GameObject("InputField");
        inputObj.transform.SetParent(parent, false);
        LayoutElement le = inputObj.AddComponent<LayoutElement>();
        le.minHeight = 60;

        Image img = inputObj.AddComponent<Image>();
        img.color = new Color(0.1f, 0.15f, 0.25f, 1f);

        TMP_InputField inputField = inputObj.AddComponent<TMP_InputField>();

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(inputObj.transform, false);
        StretchRect(textObj.AddComponent<RectTransform>());
        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.color = Color.white;
        tmp.fontSize = 22;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.margin = new Vector4(15, 0, 0, 0);
        inputField.textComponent = tmp;

        GameObject placeholderObj = new GameObject("Placeholder");
        placeholderObj.transform.SetParent(textObj.transform, false);
        StretchRect(placeholderObj.AddComponent<RectTransform>());
        TextMeshProUGUI placeholderTmp = placeholderObj.AddComponent<TextMeshProUGUI>();
        placeholderTmp.text = placeholderText;
        placeholderTmp.color = new Color(0.5f, 0.5f, 0.6f, 1f);
        placeholderTmp.fontSize = 22;
        placeholderTmp.alignment = TextAlignmentOptions.Left;
        placeholderTmp.margin = new Vector4(15, 0, 0, 0);
        inputField.placeholder = placeholderTmp;

        return inputField;
    }

    private void StretchRect(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private Texture2D CreateCircleTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float r = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - r;
                float dy = y - r;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(r - dist);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }
}
