using ShiftRush.Core;
using ShiftRush.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShiftRush.UI
{
    public partial class IllegalPrintMenu
    {
        RectTransform garage, garageLists, garagePrice;
        GameObject carMode, driverMode;
        GarageTabs garageTabs;
        Transform legacyStageLight;
        TMP_Text carTitle, carDetails, partTitle, partPrice, partStatus, fitAction, lightName, stageTag;
        Image[] statsFill;
        TMP_Text[] statRead;
        PrintMenuButton garageConfirm, garageBack, stageLight;
        PrintMenuButton[] fittingTabs;
        int garageCarIndex, fittingTab;
        bool driverWasActive;
        PartCatalog.Part selectedPart;
        string garageMessage;

        RaceCatalog.Car GarageCar => RaceCatalog.Instance?.cars[garageCarIndex];
        PartCatalog.Slot FitSlot => fittingTab == 2 ? PartCatalog.Slot.Spoiler : PartCatalog.Slot.Tyres;

        void BuildGarage()
        {
            var content = Content(MenuRouter.Garage);
            if (content == null) return;
            carMode = content.Find("Car Mode")?.gameObject;
            driverMode = content.Find("Driver Mode")?.gameObject;
            if (carMode == null) return;
            var legacy = content.parent.GetComponent<CarSelectPanel>();
            if (legacy != null) legacy.UsePrintControls = true;
            foreach (Transform child in carMode.transform) child.gameObject.SetActive(false);
            Hide(content, "Title Echo");
            Hide(content, "Title");
            Hide(content, "Live Chips");
            Hide(content, "Hotkeys");
            var tabHost = content.Find("Garage Tabs") as RectTransform;
            if (tabHost != null)
            {
                tabHost.anchorMin = tabHost.anchorMax = new Vector2(.39f, .87f);
                tabHost.anchoredPosition = Vector2.zero;
                garageTabs = content.parent.GetComponentInChildren<GarageTabs>(true);
                InkText(tabHost.Find("Key"), () => Ivory);
                legacyStageLight = tabHost.Find("Light");
                UpdateGarageTabs();
            }
            garage = Layer(carMode.transform, "Illegal Print Fitting Bay");

            PaperBox(garage, "Workshop headline", 48, 114, 642, 83, () => Sheet);
            Label(garage, "Workshop title", "GRIP PRO  /  GARAGE", 75, 116, 600, 78, 58, titleFont, () => Ink);
            PaperBox(garage, "Car dossier", 48, 223, 473, 586, () => Card);
            carTitle = Label(garage, "Car name", "", 77, 241, 416, 100, 72, titleFont, () => Ink);
            carDetails = Label(garage, "Car class", "", 79, 341, 414, 80, 23, monoFont, () => Accent, TextAlignmentOptions.TopLeft);
            string[] names = { "TOP SPEED", "ACCELERATION", "HANDLING", "BOOST", "ARMOUR", "SHOVE" };
            statsFill = new Image[names.Length];
            statRead = new TMP_Text[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                float y = 431 + i * 57;
                Label(garage, names[i], names[i], 80, y, 228, 30, 22, bodyFont, () => Ink);
                statRead[i] = Label(garage, "Metric", "", 318, y, 173, 30, 19, monoFont, () => Ink, TextAlignmentOptions.MidlineRight);
                var lane = Band(garage, "Bar track", 80, y + 34, 411, 8, () => new Color(.45f, .31f, .26f, .38f));
                statsFill[i] = Band(lane.transform, "Bar fill", 0, 0, 1920, 1080, () => Accent);
            }
            Band(garage, "Stage upper rule", 546, 223, 743, 4, () => Sheet);
            Band(garage, "Stage lower rule", 546, 802, 743, 4, () => Sheet);
            Band(garage, "Stage label paper", 546, 223, 324, 38, () => Sheet);
            stageTag = Label(garage, "Stage shot", "", 560, 225, 305, 36, 17, monoFont, () => Ink);
            PaperBox(garage, "Parts rack", 1315, 223, 557, 585, () => Card);
            garageLists = Layer(garage, "Car and part tickets");
            PaperBox(garage, "Fitting control rail", 48, 831, 1824, 151, () => Sheet);
            Label(garage, "Tabs heading", "FITTING BAY", 77, 847, 500, 30, 20, monoFont, () => Accent);
            string[] tabs = { "OVERVIEW", "TYRES", "SPOILERS" };
            fittingTabs = new PrintMenuButton[3];
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                fittingTabs[i] = Action(garage, tabs[i], 77 + i * 166, 890, 151, 57, () => SetFittingTab(index));
            }
            stageLight = Action(garage, "STAGE LIGHT", 610, 890, 211, 57, CycleStageLight);
            lightName = stageLight.GetComponentInChildren<TMP_Text>();
            stageLight.gameObject.SetActive(false); // owner, 3 Dec 2026: no light switch, the garage has one fixed light
            garageBack = Action(garage, "BACK", 841, 890, 125, 57, router.Back);
            garagePrice = Layer(garage, "Purchase ticket");
            partTitle = Label(garagePrice, "Selected item", "", 1014, 849, 466, 40, 25, bodyFont, () => Ink);
            partPrice = Label(garagePrice, "Price before buy", "", 1013, 886, 425, 52, 38, titleFont, () => Accent);
            partStatus = Label(garagePrice, "Purchase status", "", 1015, 937, 470, 29, 20, bodyFont, () => Ink);
            garageConfirm = Action(garagePrice, "SELECT CAR", 1513, 873, 329, 67, ConfirmGarage, true);
            fitAction = garageConfirm.GetComponentInChildren<TMP_Text>();
            Band(garage, "Footer paper", 48, 1003, 1824, 53, () => Sheet);
            BottomHint(garage, "C / VIEW  CAR OR DRIVER");
        }

        void UpdateGarageTabs()
        {
            garageTabs?.SetPrintTheme(Accent, AccentInk, Card, Ink);
            if (legacyStageLight != null) legacyStageLight.gameObject.SetActive(driverWasActive);
        }

        void OpenGarageView()
        {
            var catalogue = RaceCatalog.Instance;
            if (garage == null || catalogue == null || catalogue.cars.Count == 0) return;
            garageCarIndex = RaceSession.CarIndex;
            driverWasActive = driverMode != null && driverMode.activeSelf;
            UpdateGarageTabs();
            fittingTab = 0;
            selectedPart = null;
            garageMessage = "";
            RenderGarage(true);
        }

        void UpdateGarageView()
        {
            if (mountedPanel != MenuRouter.Garage || garage == null || driverMode == null) return;
            bool driver = driverMode.activeSelf;
            if (driver == driverWasActive) return;
            driverWasActive = driver;
            UpdateGarageTabs();
            activeView = driver ? null : garage;
            router.Stage?.FramePart(-1);
            if (!driver) RenderGarage(true);
        }

        void SetFittingTab(int index)
        {
            if (index == fittingTab) return;
            fittingTab = index;
            selectedPart = null;
            garageMessage = "";
            RenderGarage(true);
            MenuSounds.Shift();
        }

        void CycleStageLight()
        {
            VFX.ShowroomTime.Instance?.Cycle();
            RefreshGaragePrice();
            MenuSounds.Tick();
        }

        void RenderGarage(bool rebuild)
        {
            if (GarageCar == null || garageLists == null) return;
            var car = GarageCar;
            if (router.Stage != null && !driverWasActive)
            {
                if (router.Stage.ShownCar != car) router.Stage.Show(car);
            }
            if (rebuild)
            {
                if (garageLists.childCount > 0)
                {
                    var old = garageLists.GetChild(0);
                    old.gameObject.SetActive(false);
                    RemoveInk(old);
                    old.SetParent(null, false);
                    Destroy(old.gameObject);
                }
                var page = Layer(garageLists, "Catalogue page");
                if (fittingTab == 0)
                {
                    Label(page, "Rack label", "CAR ROSTER", 1344, 241, 495, 41, 33, titleFont, () => Accent);
                    foreach (CarTier tier in System.Enum.GetValues(typeof(CarTier)))
                    {
                        var snap = tier;
                        var b = Action(page, tier.ToString().ToUpperInvariant(), 1344 + (int)tier * 166f, 293, 155, 49, () => PickTier(snap));
                        SetTicket(b, tier == car.tier);
                    }
                    var scroll = Rail(page, "Car scroll", 1338, 360, 508, 419, false);
                    int row = 0;
                    var cars = RaceCatalog.Instance.cars;
                    for (int i = 0; i < cars.Count; i++)
                    {
                        var entry = cars[i];
                        if (entry.tier != car.tier) continue;
                        int index = i;
                        string price = PlayerProfile.CarTag(entry, p => p.ToString("N0") + " HYPE");
                        var b = RailAction(scroll, entry.displayName.ToUpperInvariant() + "\n" + price, 6 + row++ * 97f, 86f, () => PickCar(index));
                        b.gameObject.name = "Car ticket " + index;
                        SetTicket(b, i == garageCarIndex);
                    }
                    scroll.content.sizeDelta = new Vector2(0, row * 97f + 6f);
                }
                else
                {
                    Label(page, "Rack label", fittingTab == 1 ? "TYRE RACK" : "SPOILER RACK", 1344, 242, 488, 72, 44, titleFont, () => Ink);
                    var parts = PartCatalog.Instance?.For(FitSlot, car);
                    if (parts != null)
                    {
                        string fittedId = PlayerProfile.Fitted(car, FitSlot);
                        selectedPart ??= parts.Find(x => x.id == fittedId) ?? parts.Find(x => x.id == PartCatalog.StockId);
                        var scroll = Rail(page, "Part scroll", 1338, 325, 508, 455, false);
                        for (int i = 0; i < parts.Count; i++)
                        {
                            var entry = parts[i];
                            string price = entry.id == fittedId ? "FITTED" : PlayerProfile.OwnsPart(car, entry) ? "OWNED" : entry.price.ToString("N0") + " HYPE";
                            var b = RailAction(scroll, entry.displayName + "\n" + price, 6 + i * 88f, 78f, () => PickPart(entry));
                            b.gameObject.name = "Part ticket " + entry.id;
                            SetTicket(b, entry == selectedPart);
                        }
                        scroll.content.sizeDelta = new Vector2(0, parts.Count * 88f + 6f);
                    }
                }
            }
            RefreshGaragePrice();
            PreviewFit();
        }

        void PickTier(CarTier tier)
        {
            var cars = RaceCatalog.Instance.cars;
            int first = cars.FindIndex(x => x.tier == tier);
            if (first >= 0 && GarageCar.tier != tier) PickCar(first);
        }

        void PickCar(int index)
        {
            if (garageCarIndex == index) return;
            garageCarIndex = index;
            garageMessage = "";
            selectedPart = null;
            RenderGarage(true);
            FocusTicket("Car ticket " + index);
            MenuSounds.Shift();
        }

        void PickPart(PartCatalog.Part part)
        {
            selectedPart = part;
            garageMessage = "";
            foreach (var t in garageLists.GetComponentsInChildren<PrintMenuButton>())
                if (t.name.StartsWith("Part ticket ")) SetTicket(t, t.name == "Part ticket " + part.id);
            RefreshGaragePrice();
            PreviewFit();
            MenuSounds.Tick();
        }

        void FocusTicket(string name)
        {
            foreach (var t in garageLists.GetComponentsInChildren<PrintMenuButton>())
            {
                if (t.name != name) continue;
                EventSystem.current?.SetSelectedGameObject(t.gameObject);
                Reveal(t);
                return;
            }
        }

        void PreviewFit()
        {
            if (router.Stage == null || router.Stage.ShownModel == null || driverWasActive) return;
            var car = GarageCar;
            var catalog = PartCatalog.Instance;
            if (catalog == null) return;
            var tyre = fittingTab == 1 ? selectedPart : catalog.Find(PartCatalog.Slot.Tyres, PlayerProfile.Fitted(car, PartCatalog.Slot.Tyres));
            var wing = fittingTab == 2 ? selectedPart : catalog.Find(PartCatalog.Slot.Spoiler, PlayerProfile.Fitted(car, PartCatalog.Slot.Spoiler));
            CarLoadout.Apply(router.Stage.ShownModel, car, tyre, wing, false);
            router.Stage.FramePart(fittingTab - 1);
        }

        void RefreshGaragePrice()
        {
            var car = GarageCar;
            bool owned = PlayerProfile.OwnsCar(car);
            carTitle.text = car.displayName.ToUpperInvariant();
            carDetails.text = car.tier.ToString().ToUpperInvariant() + "  /  " + CarTypes.Name(car.type).ToUpperInvariant() + "\n" +
                PlayerProfile.CarTag(car, p => p.ToString("N0") + " HYPE");
            var combat = car.prefab != null ? car.prefab.GetComponent<CarCombat>() : null;
            float armour = combat != null ? combat.armour : 1f;
            float shove = combat != null ? combat.shove : 1f;
            int handling = Mathf.Min(10, car.handling + (selectedPart?.handlingBonus ?? 0));
            float[] values = { car.topSpeed / 10f, car.acceleration / 10f, handling / 10f, car.boost / 10f,
                (1.6f - armour) / 1.2f, shove / 2f };
            string[] read = { car.topSpeed + "/10", car.acceleration + "/10", handling + "/10", car.boost + "/10",
                armour.ToString("0.00") + "× DMG", shove.ToString("0.00") + "×" };
            for (int i = 0; i < values.Length; i++)
            {
                var r = statsFill[i].rectTransform;
                r.anchorMax = new Vector2(Mathf.Clamp01(values[i]), 1);
                statRead[i].text = read[i];
            }
            for (int i = 0; i < fittingTabs.Length; i++) SetTicket(fittingTabs[i], i == fittingTab);
            lightName.text = "LIGHT  /  " + (VFX.ShowroomTime.Instance?.Current ?? "NIGHT");
            stageTag.text = fittingTab == 1 ? "CAM 04  /  REAR WHEEL" : fittingTab == 2 ? "CAM 04  /  REAR DECK" : "CAM 04  /  WORKSHOP";
            if (fittingTab == 0)
            {
                partTitle.text = car.displayName.ToUpperInvariant();
                partPrice.text = PlayerProfile.CarTag(car, p => p.ToString("N0") + " HYPE");
                fitAction.text = owned ? "SELECT CAR" : "BUY CAR";
                garageConfirm.interactable = owned || (!car.RivalOnly && PlayerProfile.Hype >= car.price);
                partStatus.text = garageMessage;
                return;
            }
            if (selectedPart == null)
            {
                partTitle.text = "NO PART AVAILABLE";
                partPrice.text = "";
                partStatus.text = "";
                fitAction.text = "UNAVAILABLE";
                garageConfirm.interactable = false;
                return;
            }
            bool fitted = selectedPart.id == PlayerProfile.Fitted(car, FitSlot);
            bool partOwned = PlayerProfile.OwnsPart(car, selectedPart);
            int cost = partOwned ? 0 : selectedPart.price;
            partTitle.text = selectedPart.displayName;
            partPrice.text = cost.ToString("N0") + " HYPE";
            partStatus.text = !owned ? "Buy this car before fitting parts." : !string.IsNullOrEmpty(garageMessage) ? garageMessage : selectedPart.line;
            fitAction.text = fitted ? "FITTED" : partOwned ? "FIT PART" : "BUY & FIT";
            garageConfirm.interactable = owned && !fitted && PlayerProfile.Hype >= cost;
        }

        void ConfirmGarage()
        {
            var car = GarageCar;
            if (car == null) return;
            bool owned = PlayerProfile.OwnsCar(car);
            if (fittingTab == 0)
            {
                if (!owned && !PlayerProfile.BuyCar(car)) return;
                RaceSession.CarIndex = garageCarIndex;
                MenuSounds.Confirm();
                if (owned) { router.OpenTracks(); return; }
                garageMessage = car.displayName + " purchased.";
                RenderGarage(true);
                return;
            }
            if (!owned || selectedPart == null || !PlayerProfile.BuyPart(car, selectedPart)) return;
            PlayerProfile.Fit(car, selectedPart);
            garageMessage = selectedPart.displayName + " fitted.";
            RenderGarage(true);
            MenuSounds.Confirm();
        }
    }
}
