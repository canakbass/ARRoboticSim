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
    private GameObject contentArea;
    private GameObject fkPanel, ikPanel, workspacePanel, taskPanel;
    private List<GameObject> allPanels = new List<GameObject>();
    
    // Tab Menü
    private List<Button> menuTabButtons = new List<Button>();
    private List<TextMeshProUGUI> menuTabLabels = new List<TextMeshProUGUI>();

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
    private GameObject taskContainer;
    private TextMeshProUGUI taskStatusText;
    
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
        if (robot != null && posText != null)
        {
            Vector3 pos = robot.GetCurrentEndEffectorPosition();
            posText.text = $"X: {pos.x * 1000f:F1}  Y: {pos.y * 1000f:F1}  Z: {pos.z * 1000f:F1}";

            bool isMoving = robot.IsMoving();
            
            // UI Senkronizasyonu (Eğer robot o an bir yörünge/görev çalıştırıyorsa sliderları kitle ve canlı canlı izle)
            if (fkSliders != null && fkSliders.Length == 6)
            {
                for (int i = 0; i < 6; i++)
                {
                    if (fkSliders[i] != null)
                    {
                        fkSliders[i].interactable = !isMoving; // Hareket ederken kaydırılamasın
                        
                        if (isMoving && robot.joints[i] != null)
                        {
                            float currentDeg = robot.joints[i].xDrive.target;
                            fkSliders[i].SetValueWithoutNotify(currentDeg);
                            
                            // TextMeshPro değerini güncelle
                            var valText = fkSliders[i].transform.parent.GetComponentsInChildren<TextMeshProUGUI>()[1];
                            if (valText != null) valText.text = $"{currentDeg:F0}°";
                        }
                    }
                }
            }

            // IK Metin kutularını da senkronize et (Eğer elinle odaklanmadıysan)
            if (isMoving && ikX != null && ikY != null && ikZ != null)
            {
                if (!ikX.isFocused && !ikY.isFocused && !ikZ.isFocused)
                {
                    ikX.SetTextWithoutNotify($"{pos.x * 1000f:F1}");
                    ikY.SetTextWithoutNotify($"{pos.y * 1000f:F1}");
                    ikZ.SetTextWithoutNotify($"{pos.z * 1000f:F1}");
                }
            }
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
        if (canvasObj != null) Destroy(canvasObj);
        allPanels.Clear();

        canvasObj = new GameObject($"RoboMesh_Canvas_{gameObject.GetInstanceID()}");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        
        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080, 1920);
        scaler.matchWidthOrHeight = 0.5f;
        
        canvasObj.AddComponent<GraphicRaycaster>();

        if (FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            esObj.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
        }

        mainUIContainer = new GameObject("MainUIContainer");
        mainUIContainer.transform.SetParent(canvasObj.transform, false);
        RectTransform mainRt = mainUIContainer.AddComponent<RectTransform>();
        mainRt.anchorMin = new Vector2(0f, 0.64f);
        mainRt.anchorMax = new Vector2(1f, 1f);
        mainRt.offsetMin = Vector2.zero;
        mainRt.offsetMax = Vector2.zero;
        
        Image mainBg = mainUIContainer.AddComponent<Image>();
        mainBg.color = new Color(0.04f, 0.07f, 0.12f, 0.85f);

        VerticalLayoutGroup mainVLG = mainUIContainer.AddComponent<VerticalLayoutGroup>();
        mainVLG.spacing = 0;
        mainVLG.padding = new RectOffset(0, 0, 0, 0);
        mainVLG.childControlWidth = true;
        mainVLG.childControlHeight = false;
        mainVLG.childForceExpandHeight = false;

        GameObject headerBar = new GameObject("HeaderBar");
        headerBar.transform.SetParent(mainUIContainer.transform, false);
        LayoutElement headerLe = headerBar.AddComponent<LayoutElement>();
        headerLe.minHeight = 70;
        Image headerBg = headerBar.AddComponent<Image>();
        headerBg.color = sidebarColor;

        HorizontalLayoutGroup headerHLG = headerBar.AddComponent<HorizontalLayoutGroup>();
        headerHLG.spacing = 8;
        headerHLG.padding = new RectOffset(15, 15, 8, 8);
        headerHLG.childControlWidth = false;
        headerHLG.childControlHeight = false;
        headerHLG.childAlignment = TextAnchor.MiddleCenter;

        posText = CreateText("X:0  Y:0  Z:0", headerBar.transform, 28, accentBlue);
        posText.alignment = TextAlignmentOptions.Left;
        posText.GetComponent<RectTransform>().sizeDelta = new Vector2(500, 54);

        Button homeBtn = CreateButton("Home", headerBar.transform, () => {
            if (robot != null) robot.GoToHomePosition();
        }, buttonNormal);
        homeBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(140, 50);
        homeBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;

        Button stopBtn = CreateButton("STOP", headerBar.transform, () => {
            if (robot != null) robot.TriggerEmergencyStop("Kullanıcı tarafından durduruldu.");
        }, new Color(0.8f, 0.2f, 0.2f));
        stopBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(120, 50);
        stopBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;

        Button resetBtn = CreateButton("Sıfırla", headerBar.transform, () => {
            if (robot != null) { robot.ResetEmergencyStop(); robot.SnapToHomePosition(); }
        }, new Color(0.6f, 0.15f, 0.15f));
        resetBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(140, 50);
        resetBtn.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;

        GameObject tabGrid = new GameObject("TabGrid");
        tabGrid.transform.SetParent(mainUIContainer.transform, false);
        LayoutElement tabGridLe = tabGrid.AddComponent<LayoutElement>();
        tabGridLe.minHeight = 80;
        Image tabGridBg = tabGrid.AddComponent<Image>();
        tabGridBg.color = new Color(0.05f, 0.08f, 0.13f, 0.9f);

        GridLayoutGroup glg = tabGrid.AddComponent<GridLayoutGroup>();
        glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        glg.constraintCount = 2;
        glg.cellSize = new Vector2(520, 50);
        glg.spacing = new Vector2(4, 4);
        glg.padding = new RectOffset(10, 10, 4, 4);
        glg.childAlignment = TextAnchor.MiddleCenter;

        CreateTabButton("Görev Yöneticisi", tabGrid.transform, () => SwitchPanel(taskPanel));
        CreateTabButton("İleri Kinematik", tabGrid.transform, () => SwitchPanel(fkPanel));
        CreateTabButton("Ters Kinematik", tabGrid.transform, () => SwitchPanel(ikPanel));
        CreateTabButton("Çalışma Uzayı", tabGrid.transform, () => SwitchPanel(workspacePanel));

        contentArea = new GameObject("ContentArea");
        contentArea.transform.SetParent(mainUIContainer.transform, false);
        LayoutElement contentLe = contentArea.AddComponent<LayoutElement>();
        contentLe.flexibleHeight = 1;

        Image contentImg = contentArea.AddComponent<Image>();
        contentImg.color = panelColor;

        VerticalLayoutGroup contentVLG = contentArea.AddComponent<VerticalLayoutGroup>();
        contentVLG.spacing = 5;
        contentVLG.padding = new RectOffset(15, 15, 10, 10);
        contentVLG.childControlWidth = true;
        contentVLG.childForceExpandHeight = false;

        CreateTaskPanel();
        CreateFKPanel();
        CreateIKPanel();
        CreateWorkspacePanel();

        SwitchPanel(fkPanel);
    }

    private void CreateTabButton(string text, Transform parent, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = new GameObject("TabBtn_" + text);
        btnObj.transform.SetParent(parent, false);

        Image img = btnObj.AddComponent<Image>();
        img.color = buttonNormal;

        Button btn = btnObj.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        TextMeshProUGUI tmp = CreateText(text, btnObj.transform, 26, textNormal, FontStyles.Bold);
        tmp.alignment = TextAlignmentOptions.Center;
        RectTransform rt = tmp.GetComponent<RectTransform>();
        StretchRect(rt);

        menuTabButtons.Add(btn);
        menuTabLabels.Add(tmp);
    }

    private void CreateTaskPanel()
    {
        taskPanel = new GameObject("TaskPanel");
        taskPanel.transform.SetParent(contentArea.transform, false);
        taskPanel.AddComponent<RectTransform>();
        VerticalLayoutGroup vlg = taskPanel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8; vlg.childControlWidth = true; vlg.childForceExpandHeight = false;
        allPanels.Add(taskPanel);

        taskStatusText = CreateText("Durum: Bekliyor", taskPanel.transform, 20, accentBlue);
        
        GameObject scrollView = new GameObject("TaskScrollView");
        scrollView.transform.SetParent(taskPanel.transform, false);
        RectTransform svRt = scrollView.AddComponent<RectTransform>();
        svRt.sizeDelta = new Vector2(0, 300);
        LayoutElement svLe = scrollView.AddComponent<LayoutElement>();
        svLe.flexibleHeight = 1;
        svLe.minHeight = 250;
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
        RectTransform tcRt = taskContainer.AddComponent<RectTransform>();
        tcRt.anchorMin = new Vector2(0, 1); tcRt.anchorMax = new Vector2(1, 1);
        tcRt.pivot = new Vector2(0.5f, 1);
        
        GridLayoutGroup vlgC = taskContainer.AddComponent<GridLayoutGroup>();
        vlgC.cellSize = new Vector2(330, 90);
        vlgC.spacing = new Vector2(10, 10);
        vlgC.padding = new RectOffset(10, 10, 10, 10);
        vlgC.childAlignment = TextAnchor.UpperCenter;
        vlgC.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        vlgC.constraintCount = 3;
        
        UnityEngine.UI.ContentSizeFitter csf = taskContainer.AddComponent<UnityEngine.UI.ContentSizeFitter>();
        csf.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        
        scrollRect.viewport = vpRt;
        scrollRect.content = tcRt;

        GameObject cmdRow = new GameObject("CmdRow");
        cmdRow.transform.SetParent(taskPanel.transform, false);
        HorizontalLayoutGroup cmdHlg = cmdRow.AddComponent<HorizontalLayoutGroup>();
        cmdHlg.spacing = 5; cmdHlg.childControlWidth = true; cmdHlg.childForceExpandWidth = true;
        cmdRow.AddComponent<LayoutElement>().minHeight = 45;

        CreateButton("+ Git", cmdRow.transform, () => {
            if (robot == null) return;
            float[] currentAngles = new float[6];
            for (int i = 0; i < 6; i++) {
                if (robot.joints[i] != null) currentAngles[i] = robot.joints[i].xDrive.target * Mathf.Deg2Rad;
            }
            currentTasks.Add(new RobotController.RobotTask { type = RobotController.RobotTaskType.MoveTo, targetAnglesRad = currentAngles });
            RefreshTaskListUI();
        }, buttonNormal).GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;

        CreateButton("+ Bekle", cmdRow.transform, () => {
            currentTasks.Add(new RobotController.RobotTask { type = RobotController.RobotTaskType.Wait, waitTime = 2.0f });
            RefreshTaskListUI();
        }, buttonNormal).GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;

        CreateButton("+ Tut", cmdRow.transform, () => {
            currentTasks.Add(new RobotController.RobotTask { type = RobotController.RobotTaskType.Pick });
            RefreshTaskListUI();
        }, buttonNormal).GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;

        CreateButton("+ Bırak", cmdRow.transform, () => {
            currentTasks.Add(new RobotController.RobotTask { type = RobotController.RobotTaskType.Place });
            RefreshTaskListUI();
        }, buttonNormal).GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;

        GameObject actRow = new GameObject("ActRow");
        actRow.transform.SetParent(taskPanel.transform, false);
        HorizontalLayoutGroup actHlg = actRow.AddComponent<HorizontalLayoutGroup>();
        actHlg.spacing = 5; actHlg.childControlWidth = true; actHlg.childForceExpandWidth = true;
        actRow.AddComponent<LayoutElement>().minHeight = 45;

        CreateButton("ÇALIŞTIR", actRow.transform, () => {
            if (robot != null && currentTasks.Count > 0) robot.ExecuteTaskSequence(currentTasks);
        }, new Color(0.2f, 0.7f, 0.3f)).GetComponentInChildren<TextMeshProUGUI>().fontSize = 18;

        CreateButton("Temizle", actRow.transform, () => {
            currentTasks.Clear();
            RefreshTaskListUI();
        }, new Color(0.7f, 0.2f, 0.2f)).GetComponentInChildren<TextMeshProUGUI>().fontSize = 18;
    }

    private void RefreshTaskListUI()
    {
        foreach (Transform child in taskContainer.transform) Destroy(child.gameObject);

        if (currentTasks.Count == 0)
        {
            CreateText("Görev Listesi Boş", taskContainer.transform, 22, textNormal).alignment = TextAlignmentOptions.Center;
            return;
        }

        for (int i = 0; i < currentTasks.Count; i++)
        {
            int index = i;
            var t = currentTasks[i];
            GameObject row = new GameObject("TaskRow_" + i);
            row.transform.SetParent(taskContainer.transform, false);

            Image bg = row.AddComponent<Image>();
            bg.color = new Color(0.12f, 0.15f, 0.20f, 1f);

            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.childControlWidth = true; hlg.childForceExpandWidth = false;
            hlg.childControlHeight = true; hlg.childForceExpandHeight = false;
            hlg.spacing = 10;
            hlg.padding = new RectOffset(10, 10, 10, 10);
            hlg.childAlignment = TextAnchor.MiddleLeft;

            LayoutElement rowLe = row.AddComponent<LayoutElement>();

            // Drag Handle
            Button dragHandle = CreateButton("≡", row.transform, () => {}, textNormal);
            dragHandle.GetComponent<LayoutElement>().minWidth = 50;
            dragHandle.GetComponentInChildren<TextMeshProUGUI>().fontSize = 36;
            TaskDragHandler dragHandler = dragHandle.gameObject.AddComponent<TaskDragHandler>();
            dragHandler.container = taskContainer.transform;
            dragHandler.targetRow = row.transform;
            dragHandler.onReorder = (oldIdx, newIdx) => {
                var item = currentTasks[oldIdx];
                currentTasks.RemoveAt(oldIdx);
                currentTasks.Insert(newIdx, item);
                RefreshTaskListUI();
            };

            string listStr = "";
            if (t.type == RobotController.RobotTaskType.MoveTo) listStr = $"{i + 1}. Git";
            else if (t.type == RobotController.RobotTaskType.Wait) listStr = $"{i + 1}. Bekle";
            else if (t.type == RobotController.RobotTaskType.Pick) listStr = $"{i + 1}. Tut";
            else if (t.type == RobotController.RobotTaskType.Place) listStr = $"{i + 1}. Bırak";

            TextMeshProUGUI txt = CreateText(listStr, row.transform, 26, textNormal);
            txt.alignment = TextAlignmentOptions.Left;
            txt.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

            Button btnCopy = CreateButton("+", row.transform, () => {
                var copy = new RobotController.RobotTask { type = t.type, waitTime = t.waitTime };
                if (t.targetAnglesRad != null) {
                    copy.targetAnglesRad = new float[6];
                    System.Array.Copy(t.targetAnglesRad, copy.targetAnglesRad, 6);
                }
                currentTasks.Insert(index + 1, copy);
                RefreshTaskListUI();
            }, new Color(0.2f, 0.6f, 0.2f));
            btnCopy.GetComponent<LayoutElement>().minWidth = 50;
            btnCopy.GetComponentInChildren<TextMeshProUGUI>().fontSize = 28;

            Button btnDelete = CreateButton("Sil", row.transform, () => {
                currentTasks.RemoveAt(index);
                RefreshTaskListUI();
            }, new Color(0.8f, 0.2f, 0.2f));
            btnDelete.GetComponent<LayoutElement>().minWidth = 55;
            btnDelete.GetComponentInChildren<TextMeshProUGUI>().fontSize = 24;
        }
    }

    public void UpdateTaskStatus(string status)
    {
        if (taskStatusText != null) taskStatusText.text = "Durum: " + status;
    }

    private void CreateFKPanel()
    {
        fkPanel = new GameObject("FKPanel");
        fkPanel.transform.SetParent(contentArea.transform, false);
        fkPanel.AddComponent<RectTransform>();
        VerticalLayoutGroup vlg = fkPanel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 2; vlg.childControlWidth = true; vlg.childForceExpandHeight = false;
        allPanels.Add(fkPanel);

        float[] mins = { -180, -130, -145, -270, -115, -270 };
        float[] maxs = {  180, 147.5f, 145,  270,  140,  270 };

        for (int i = 0; i < 6; i++)
        {
            int index = i;
            GameObject row = new GameObject($"J{i+1}_Row");
            row.transform.SetParent(fkPanel.transform, false);
            row.AddComponent<LayoutElement>().minHeight = 32;
            HorizontalLayoutGroup hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 6; 
            hlg.childControlWidth = false; 
            hlg.childControlHeight = false; 
            hlg.childAlignment = TextAnchor.MiddleCenter;

            TextMeshProUGUI label = CreateText($"J{i+1}", row.transform, 28, accentBlue, FontStyles.Bold);
            label.GetComponent<RectTransform>().sizeDelta = new Vector2(45, 32);

            GameObject sliderObj = new GameObject("Slider");
            sliderObj.transform.SetParent(row.transform, false);
            RectTransform sliderRt = sliderObj.AddComponent<RectTransform>();
            sliderRt.sizeDelta = new Vector2(450, 32);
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

            TextMeshProUGUI valText = CreateText("0°", row.transform, 28, textNormal);
            valText.GetComponent<RectTransform>().sizeDelta = new Vector2(85, 32);

            slider.onValueChanged.AddListener((val) => {
                valText.text = $"{val:F0}°";
                OnFKSliderChanged();
            });

            fkSliders[i] = slider;
        }
    }

    private void OnFKSliderChanged()
    {
        if (robot == null || robot.IsMoving()) return;
        float[] angles = new float[6];
        for (int i = 0; i < 6; i++) angles[i] = fkSliders[i].value;
        robot.MoveToAnglesSmoothDeg(angles, 0.5f, 10);
        
        if (ikX != null && ikY != null && ikZ != null)
        {
            Vector3 pos = robot.GetCurrentEndEffectorPosition();
            ikX.text = $"{pos.x * 1000f:F1}";
            ikY.text = $"{pos.y * 1000f:F1}";
            ikZ.text = $"{pos.z * 1000f:F1}";
        }
    }

    private void CreateIKPanel()
    {
        ikPanel = new GameObject("IKPanel");
        ikPanel.transform.SetParent(contentArea.transform, false);
        ikPanel.AddComponent<RectTransform>();
        VerticalLayoutGroup vlg = ikPanel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8; vlg.childControlWidth = true; vlg.childForceExpandHeight = false;
        allPanels.Add(ikPanel);

        ikX = CreateInputField("X (mm)", ikPanel.transform);
        ikY = CreateInputField("Y (mm)", ikPanel.transform);
        ikZ = CreateInputField("Z (mm)", ikPanel.transform);

        ikErrorText = CreateText("", ikPanel.transform, 20, new Color(0.9f, 0.3f, 0.3f));

        CreateButton("Hesapla ve Git", ikPanel.transform, () => {
            if (robot == null || robot.IsMoving()) return;
            if (float.TryParse(ikX.text, out float x) && float.TryParse(ikY.text, out float y) && float.TryParse(ikZ.text, out float z))
            {
                ikErrorText.text = "Hesaplanıyor...";
                ikErrorText.color = textNormal;
                
                Vector3 targetPos = new Vector3(x / 1000f, y / 1000f, z / 1000f);
                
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
                    
                    for (int i = 0; i < 6; i++)
                    {
                        float deg = solutionRad[i] * Mathf.Rad2Deg;
                        if (fkSliders[i] != null)
                            fkSliders[i].SetValueWithoutNotify(deg);
                    }
                    
                    string angles = "Açılar: ";
                    for (int i = 0; i < 6; i++)
                    {
                        angles += $"J{i+1}:{solutionRad[i] * Mathf.Rad2Deg:F0}° ";
                    }
                    ikResultText.text = angles;
                }
                else
                {
                    ikErrorText.text = "Hedefe ulaşılamadı!";
                    ikErrorText.color = new Color(0.9f, 0.3f, 0.3f);
                    ikResultText.text = "";
                }
            }
            else
            {
                ikErrorText.text = "Geçerli sayılar girin!";
                ikErrorText.color = new Color(0.9f, 0.3f, 0.3f);
            }
        }, accentBlue);
        
        GameObject resultBox = new GameObject("IKResultBox");
        resultBox.transform.SetParent(ikPanel.transform, false);
        LayoutElement rle = resultBox.AddComponent<LayoutElement>();
        rle.minHeight = 60;
        Image rImg = resultBox.AddComponent<Image>();
        rImg.color = new Color(0.06f, 0.1f, 0.16f, 0.8f);
        
        ikResultText = CreateText("", resultBox.transform, 24, accentBlue);
        ikResultText.alignment = TextAlignmentOptions.TopLeft;
        RectTransform ikResRt = ikResultText.GetComponent<RectTransform>();
        StretchRect(ikResRt);
        ikResRt.offsetMin = new Vector2(10, 5);
        ikResRt.offsetMax = new Vector2(-10, -5);
    }

    private void CreateWorkspacePanel()
    {
        workspacePanel = new GameObject("WorkspacePanel");
        workspacePanel.transform.SetParent(contentArea.transform, false);
        workspacePanel.AddComponent<RectTransform>();
        VerticalLayoutGroup vlg = workspacePanel.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 10; vlg.childControlWidth = true; vlg.childForceExpandHeight = false;
        allPanels.Add(workspacePanel);

        wsStepInput = CreateInputField("Adım Derecesi (Örn: 15)", workspacePanel.transform);
        wsResultText = CreateText("Analiz Bekleniyor...", workspacePanel.transform, 24, textNormal);
        wsResultText.gameObject.AddComponent<LayoutElement>().minHeight = 50;

        CreateButton("Analizi Başlat", workspacePanel.transform, () => {
            if (robot == null) return;
            float step = 15f;
            if (float.TryParse(wsStepInput.text, out float s)) step = s;
            if (step < 8f) step = 8f;
            
            wsResultText.text = "Taranıyor...";
            robot.StartWorkspaceAnalysis(step, (points, isDone) => {
                DrawParticleCloud(points);
                wsResultText.text = $"Nokta: {points.Count} | {(isDone ? "TAMAMLANDI" : "Taranıyor...")}";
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
        // Legacy gölgelendirici derlemeye (APK) dahil edilmemiş olabilir; o durumda Shader.Find null döner.
        // "Sprites/Default" projede "Always Included Shaders" listesindedir.
        Shader particleShader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        if (particleShader == null) particleShader = Shader.Find("Sprites/Default");
        Material particleMat = new Material(particleShader);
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
        
        // Tab vurgulama
        GameObject[] panelOrder = { taskPanel, fkPanel, ikPanel, workspacePanel };
        for (int i = 0; i < menuTabButtons.Count && i < panelOrder.Length; i++)
        {
            bool active = (panelOrder[i] == targetPanel);
            menuTabButtons[i].GetComponent<Image>().color = active ? accentBlue : buttonNormal;
            menuTabLabels[i].color = active ? Color.white : textNormal;
        }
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

    private Button CreateButton(string text, Transform parent, UnityEngine.Events.UnityAction onClick, Color bgColor)
    {
        GameObject btnObj = new GameObject("Button");
        btnObj.transform.SetParent(parent, false);
        LayoutElement le = btnObj.AddComponent<LayoutElement>();
        le.minHeight = 45;

        Image img = btnObj.AddComponent<Image>();
        img.color = bgColor;

        Button btn = btnObj.AddComponent<Button>();
        btn.onClick.AddListener(onClick);

        TextMeshProUGUI tmp = CreateText(text, btnObj.transform, 18, Color.white, FontStyles.Bold);
        StretchRect(tmp.GetComponent<RectTransform>());

        return btn;
    }

    private TMP_InputField CreateInputField(string placeholderText, Transform parent)
    {
        GameObject inputObj = new GameObject("InputField");
        inputObj.transform.SetParent(parent, false);
        LayoutElement le = inputObj.AddComponent<LayoutElement>();
        le.minHeight = 40;

        Image img = inputObj.AddComponent<Image>();
        img.color = new Color(0.1f, 0.15f, 0.25f, 1f);

        TMP_InputField inputField = inputObj.AddComponent<TMP_InputField>();

        GameObject textObj = new GameObject("Text");
        textObj.transform.SetParent(inputObj.transform, false);
        StretchRect(textObj.AddComponent<RectTransform>());
        TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
        tmp.color = Color.white;
        tmp.fontSize = 18;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.margin = new Vector4(10, 0, 0, 0);
        inputField.textComponent = tmp;

        GameObject placeholderObj = new GameObject("Placeholder");
        placeholderObj.transform.SetParent(textObj.transform, false);
        StretchRect(placeholderObj.AddComponent<RectTransform>());
        TextMeshProUGUI placeholderTmp = placeholderObj.AddComponent<TextMeshProUGUI>();
        placeholderTmp.text = placeholderText;
        placeholderTmp.color = new Color(0.5f, 0.5f, 0.6f, 1f);
        placeholderTmp.fontSize = 18;
        placeholderTmp.alignment = TextAlignmentOptions.Left;
        placeholderTmp.margin = new Vector4(10, 0, 0, 0);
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
