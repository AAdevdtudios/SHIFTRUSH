using System;
using System.Collections.Generic;
using ShiftRush.Core;
using ShiftRush.Vehicles;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiftRush.UI
{
    public sealed partial class PrintMenuDocument
    {
        int carIndex, fitTab, driverStyle, colour;
        DriverSlot driverSlot;
        DriverBody? shownBody;
        PartCatalog.Part part;
        VFX.DriftToonSettings.TyreStyle fxStyle;
        static readonly string[] FitNames = { "Collection", "Tyres", "Spoilers", "Tyre FX", "Body Map" };
        const int DriftFxTab = 3, BodyMapTab = 4;
        VisualElement bodyMap;
        const string GarageChartKey = "GripPro.StreetFrequency.CarChart";
        RaceCatalog.Car Car => RaceCatalog.Instance.cars[carIndex];
        PartCatalog.Slot PartSlot => fitTab == 1 ? PartCatalog.Slot.Tyres : PartCatalog.Slot.Spoiler;

        void DrawCar()
        {
            var catalog = RaceCatalog.Instance;
            if (catalog == null || catalog.cars.Count == 0) return;
            carIndex = Mathf.Clamp(carIndex, 0, catalog.cars.Count - 1);
            var car = Car;
            bool owned = PlayerProfile.OwnsCar(car);
            bool shopping = fitTab is 1 or 2 or DriftFxTab;
            bool mapping = fitTab == BodyMapTab;
            page.EnableInClassList("sf-collection", fitTab == 0);
            page.EnableInClassList("sf-body-map-open", mapping);
            bodyMap?.RemoveFromHierarchy();
            bodyMap = null;
            garageRoot?.RemoveFromHierarchy();
            garageRoot = null;
            pinLayer = null;
            bodyPins = null;
            showroom?.FrameGarage();
            if (showroom != null)
            {
                showroom.PreviewLensScale = shopping ? 1.35f : mapping ? .88f : .82f; // full screen: the part close-ups need a wider lens
                showroom.CloseUpLift = shopping ? .2f : 0f; // the drawer covers the lower part of the screen
                // Collection: the car sits right of the stats card and above the car row. Body Map: a touch right of centre.
                showroom.ScreenShift = fitTab == 0 ? new Vector2(.14f, .06f) : mapping ? (CatalogueView ? new Vector2(.04f, .05f) : new Vector2(.06f, -.13f)) : Vector2.zero;
                if (showroom.ShownCar != car) showroom.Show(car);
            }
            var model = showroom?.ShownModel;
            var parts = PartCatalog.Instance;
            List<PartCatalog.Part> compatible = null;
            if (shopping && fitTab != DriftFxTab && parts != null)
            {
                compatible = parts.For(PartSlot, car);
                part ??= compatible.Find(x => x.id == PlayerProfile.Fitted(car, PartSlot)) ?? compatible.Find(x => x.id == PartCatalog.StockId);
            }
            if (model != null)
            {
                var tyre = fitTab == 1 ? part : parts?.Find(PartCatalog.Slot.Tyres, PlayerProfile.Fitted(car, PartCatalog.Slot.Tyres));
                var spoiler = fitTab == 2 ? part : parts?.Find(PartCatalog.Slot.Spoiler, PlayerProfile.Fitted(car, PartCatalog.Slot.Spoiler));
                CarLoadout.Apply(model, car, tyre, spoiler, false);
                CarPaint.Apply(model, car);
                showroom.SitOnFloor(); // new tyres sit on the floor, not in it
            }
            showroom?.FramePart(shopping ? (fitTab == DriftFxTab ? 0 : fitTab - 1) : -1);
            var driftFx = VFX.DriftToonSettings.Instance;
            if (fitTab == DriftFxTab) fxStyle ??= driftFx?.ChosenStyle;
            if (model != null) VFX.DriftFxPreview.Show(model, fitTab == DriftFxTab ? fxStyle : null);
            SetPreview(page.Q("stage"), fitTab == DriftFxTab ? "Rear wheel / Drift FX / " + fxStyle?.displayName
                : shopping ? (fitTab == 1 ? "Rear wheel / " : "Rear deck / ") + part?.displayName
                : car.displayName + " / Workshop");
            SelectGarageTab(page, true);

            // The old garage panels (title card, fitting bay, strip) are cleared and hidden: every car screen is
            // built fresh in the Street Frequency garage layout below.
            foreach (var old in new[] { "spec", "stats", "tool-left", "categories", "tool-mid", "tool-right" }) Clear(page, old);
            ClearScroll(page, "items");
            page.AddToClassList("sf-garage-v2");
            garageRoot?.RemoveFromHierarchy();
            garageRoot = null;
            if (mapping)
            {
                DrawBodyMap(model);
                return;
            }
            garageRoot = AddBox(page, "sf-body-map sf-garage");
            garageRoot.pickingMode = PickingMode.Ignore;
            if (!shopping) DrawCollection(car, owned, catalog);
            else DrawPartDrawer(car, owned, compatible, driftFx);
        }

        VisualElement garageRoot;

        void GarageHead(VisualElement host, string kicker, string name, string sub)
        {
            var head = AddBox(host, "sf-wb-head");
            head.pickingMode = PickingMode.Ignore;
            AddLabel(head, kicker, "stamp sf-wb-kicker");
            AddLabel(head, name.ToUpperInvariant(), "sf-wb-name");
            AddLabel(head, sub, "stamp sf-wb-kicker");
        }

        string CarStatus(RaceCatalog.Car car, bool owned) =>
            RaceSession.Car == car ? "CURRENT CAR" : owned ? "IN YOUR GARAGE" : car.RivalOnly ? "WIN IT IN STORY" : Money(car.price);

        // 01 / Collection: name, stats card and the big action on the left, tier tabs and the car row bottom right.
        void DrawCollection(RaceCatalog.Car car, bool owned, RaceCatalog catalog)
        {
            var root = garageRoot;
            GarageHead(root, (carIndex + 1).ToString("00") + " / COLLECTION", car.displayName,
                car.tier.ToString().ToUpperInvariant() + " / " + CarStatus(car, owned));

            var rooms = VFX.GarageRooms.Instance;
            if (rooms != null && rooms.rooms.Length > 1)
            {
                var toggle = AddBox(root, "row sf-wb-toggle");
                for (int i = 0; i < rooms.rooms.Length; i++)
                {
                    int room = i;
                    AddButton(toggle, rooms.rooms[i].name.ToUpperInvariant(), () => RefreshCar("room-" + room, () => rooms.Choose(room)), "room-" + i, rooms.Current == i);
                }
            }

            var left = AddBox(root, "sf-g-left");
            var card = AddBox(left, "sf-g-stats");
            var top = AddBox(card, "row between sf-g-stats-top");
            AddLabel(top, "OVERALL STATS", "stamp sf-g-stats-title");
            DrawCarRatings(card, car, top);
            AddLabel(card, "COMBAT RATINGS SCALED FROM ARMOUR AND SHOVE", "stamp sf-g-note");
            bool allowed = owned || (!car.RivalOnly && PlayerProfile.Hype >= car.price);
            string label = owned ? "SELECT CAR" : car.RivalOnly ? "WIN IT IN STORY" : "BUY CAR  ·  " + Money(car.price);
            var action = AddButton(left, label, () =>
            {
                if (!owned && !PlayerProfile.BuyCar(car)) return;
                RaceSession.CarIndex = carIndex;
                MenuSounds.Confirm();
                SelectFitTab(BodyMapTab);
            }, "checkout", primary: true);
            action.AddToClassList("sf-g-cta");
            action.SetEnabled(allowed);

            var shelf = AddBox(root, "sf-g-shelf");
            var bar = AddBox(shelf, "row between sf-g-shelf-bar");
            var tiers = AddBox(bar, "row sf-g-tiers");
            foreach (CarTier tier in Enum.GetValues(typeof(CarTier)))
            {
                var index = catalog.cars.FindIndex(x => x.tier == tier);
                if (index < 0) continue;
                AddButton(tiers, tier.ToString().ToUpperInvariant(), () => RefreshCar("car-" + index, () => carIndex = index), "tier-" + tier, car.tier == tier)
                    .AddToClassList("sf-g-tier");
            }
            AddLabel(bar, "BALANCE / " + Money(PlayerProfile.Hype), "stamp sf-g-balance");
            var rail = SideRail(shelf, "sf-g-rail");
            for (int i = 0; i < catalog.cars.Count; i++)
            {
                var entry = catalog.cars[i];
                int index = i;
                var tile = AddButton(rail.contentContainer, "", () => RefreshCar("car-" + index, () => carIndex = index), "car-" + i, i == carIndex);
                tile.AddToClassList("sf-g-car");
                var pic = AddBox(tile, "sf-g-car-pic");
                pic.pickingMode = PickingMode.Ignore;
                SetPicture(pic, entry.thumbnail);
                AddLabel(tile, entry.displayName.ToUpperInvariant(), "sf-g-car-name");
                AddLabel(tile, PlayerProfile.CarTag(entry, Money).ToUpperInvariant(), "stamp sf-g-car-tag");
            }
        }

        static ScrollView SideRail(VisualElement host, string classes)
        {
            var rail = new ScrollView(ScrollViewMode.Horizontal)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden
            };
            foreach (var cls in classes.Split(' ')) rail.AddToClassList(cls);
            host.Add(rail);
            rail.RegisterCallback<WheelEvent>(wheel =>
            {
                float max = Mathf.Max(0f, rail.contentContainer.layout.width - rail.contentViewport.layout.width);
                if (max <= 1f) return;
                float delta = Mathf.Abs(wheel.delta.x) > Mathf.Abs(wheel.delta.y) ? wheel.delta.x : wheel.delta.y;
                rail.scrollOffset = new Vector2(Mathf.Clamp(rail.scrollOffset.x + delta * 24f, 0f, max), 0f);
                wheel.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            return rail;
        }

        // A part category (Tyres, Spoilers, Tyre FX): the close-up stays on top, the drawer opens underneath with
        // the options on the left and the receipt on the right.
        void DrawPartDrawer(RaceCatalog.Car car, bool owned, List<PartCatalog.Part> compatible, VFX.DriftToonSettings driftFx)
        {
            var root = garageRoot;
            bool fx = fitTab == DriftFxTab;
            GarageHead(root, (carIndex + 1).ToString("00") + " / WORKSHOP", car.displayName,
                car.tier.ToString().ToUpperInvariant() + " / " + CarStatus(car, owned));
            var foot = AddBox(root, "row between sf-g-stage-foot");
            foot.pickingMode = PickingMode.Ignore;
            AddButton(foot, "‹  CHANGE CAR", () => SelectFitTab(0), "change-car").AddToClassList("sf-wb-change");
            AddLabel(foot, fx ? "DRIFT FX PREVIEW" : fitTab == 1 ? "WHEEL CLOSE-UP" : "REAR DECK", "stamp sf-wb-preview");

            var drawer = AddBox(root, "row sf-g-drawer");
            var deskBox = AddBox(drawer, "sf-g-desk");
            var head = AddBox(deskBox, "row sf-g-desk-head");
            AddButton(head, "‹  ALL CATEGORIES", () => SelectFitTab(BodyMapTab), "all-categories").AddToClassList("sf-g-back");
            AddLabel(head, fx ? "TYRE FX" : fitTab == 1 ? "TYRES" : "SPOILERS", "sf-g-desk-title");
            var grid = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden
            };
            grid.AddToClassList("sf-g-items");
            deskBox.Add(grid);
            var items = grid.contentContainer;
            var receipt = AddBox(drawer, "sf-g-receipt");

            if (fx)
            {
                if (driftFx == null || fxStyle == null) { AddLabel(receipt, "NONE AVAILABLE", "sf-g-receipt-name"); return; }
                var chosen = driftFx.ChosenStyle;
                foreach (var entry in driftFx.tyreStyles)
                    ItemTile(items, entry.displayName, entry == chosen ? "EQUIPPED" : "FREE", entry.line,
                        () => RefreshCar("fx-" + entry.id, () => fxStyle = entry), "fx-" + entry.id, fxStyle == entry);
                bool equipped = fxStyle == chosen;
                AddLabel(receipt, fxStyle.displayName.ToUpperInvariant(), "sf-g-receipt-name");
                var setup = AddBox(receipt, "sf-g-setup");
                AddLabel(setup, "EVERY CAR", "stamp sf-g-setup-title");
                AddLabel(setup, fxStyle.line, "sf-g-receipt-line");
                ReceiptRow(receipt, "Price", "Free", true);
                ReceiptRow(receipt, "Balance", Money(PlayerProfile.Hype), true);
                ReceiptAction(receipt, equipped ? "EQUIPPED" : "EQUIP", () =>
                {
                    VFX.DriftToonSettings.Choose(fxStyle);
                    MenuSounds.Confirm();
                    RefreshCar("fx-" + fxStyle.id);
                }, !equipped);
                return;
            }

            if (compatible != null)
                foreach (var entry in compatible)
                {
                    bool equipped = PlayerProfile.Fitted(car, PartSlot) == entry.id;
                    bool hasPart = PlayerProfile.OwnsPart(car, entry);
                    ItemTile(items, entry.displayName,
                        equipped ? "FITTED" : hasPart ? "OWNED" : entry.price == 0 ? "STOCK" : Money(entry.price),
                        PartImpact(car, entry), () => RefreshCar("part-" + entry.id, () => part = entry), "part-" + entry.id, part == entry);
                }
            if (part == null) { AddLabel(receipt, "NO PARTS YET", "sf-g-receipt-name"); return; }
            bool fitted = PlayerProfile.Fitted(car, PartSlot) == part.id;
            bool partOwned = PlayerProfile.OwnsPart(car, part);
            int cost = partOwned ? 0 : part.price;
            AddLabel(receipt, part.displayName.ToUpperInvariant(), "sf-g-receipt-name");
            var stats = AddBox(receipt, "sf-g-setup");
            AddLabel(stats, fitted ? "FITTED SETUP" : "WITH THIS PART", "stamp sf-g-setup-title");
            ReceiptRow(stats, "Handling", Handling(car, part) + "/10");
            if (part.slot == PartCatalog.Slot.Tyres)
                ReceiptRow(stats, "Tyre drift", part.driftStep < 0 ? "Tidier" : part.driftStep > 0 ? "Looser" : "Standard");
            else
                ReceiptRow(stats, "Downforce", part.downforce <= 0f ? "Standard" : "+" + part.downforce.ToString("0.0"));
            ReceiptRow(receipt, "Part price", cost == 0 ? (part.price == 0 ? "Stock" : "Owned") : Money(cost), true);
            ReceiptRow(receipt, "Balance", Money(PlayerProfile.Hype), true);
            if (!owned) AddLabel(receipt, "Buy this car before fitting parts.", "sf-g-receipt-line");
            ReceiptAction(receipt, fitted ? "FITTED" : partOwned ? "FIT PART" : "BUY & FIT", () =>
            {
                if (!owned || !PlayerProfile.BuyPart(car, part)) return;
                PlayerProfile.Fit(car, part);
                MenuSounds.Confirm();
                RefreshCar("part-" + part.id);
            }, owned && !fitted && PlayerProfile.Hype >= cost);
        }

        void ItemTile(VisualElement host, string title, string price, string impact, Action pick, string id, bool selected)
        {
            var tile = AddButton(host, "", pick, id, selected);
            tile.AddToClassList("sf-g-item");
            AddLabel(tile, title.ToUpperInvariant(), "sf-g-item-title");
            AddLabel(tile, price, "stamp sf-g-item-price");
            if (!string.IsNullOrEmpty(impact)) AddLabel(tile, impact.Replace("\n", "  ·  "), "sf-g-item-impact");
            tile.tooltip = impact;
        }

        void ReceiptRow(VisualElement host, string name, string value, bool highlight = false)
        {
            var row = AddBox(host, "row between sf-g-receipt-row");
            AddLabel(row, name, "sf-g-receipt-key");
            AddLabel(row, value, highlight ? "sf-g-receipt-value sf-g-lime" : "sf-g-receipt-value");
        }

        void ReceiptAction(VisualElement host, string label, Action confirm, bool allowed)
        {
            var button = AddButton(host, label, confirm, "checkout", primary: true);
            button.AddToClassList("sf-g-cta");
            button.SetEnabled(allowed);
        }

        // Workshop: the car fills the stage with a card pinned to each part it can change (Body Map), or, for
        // players who'd rather not hunt for pins, a plain row of the same cards under the car (Catalogue).
        // Pins follow the real wheels, wing and cabin of whichever car is on the plinth, every frame.
        const string WorkshopViewKey = "GripPro.Garage.WorkshopView";
        static bool CatalogueView => PlayerPrefs.GetInt(WorkshopViewKey, 0) != 0;
        const float PinLeadAbove = 70f, PinLeadBelow = 120f, PinGap = 16f;

        sealed class BodyPin
        {
            internal Button card;
            internal VisualElement dot;
            internal Showroom.Anchor anchor;
            internal bool above, shown;
            internal Vector2 at;      // the part on screen, in pin layer space
            internal Rect rect;       // where the card sits
        }
        BodyPin[] bodyPins;
        VisualElement pinLayer;

        readonly struct WorkshopPart
        {
            internal readonly string title, line, id;
            internal readonly Showroom.Anchor anchor;
            internal readonly bool above;
            internal WorkshopPart(string title, string line, string id, Showroom.Anchor anchor, bool above)
            { this.title = title; this.line = line; this.id = id; this.anchor = anchor; this.above = above; }
        }

        static readonly WorkshopPart[] WorkshopParts =
        {
            new("TYRES", "GRIP AND DRIFT", "tyres", Showroom.Anchor.FrontWheel, false),
            new("SPOILERS", "REAR AERO", "spoilers", Showroom.Anchor.Spoiler, true),
            new("TYRE FX", "DRIFT TRAILS", "fx", Showroom.Anchor.RearWheel, false),
            new("DRIVER", "OUTFIT AND FIT", "driver", Showroom.Anchor.Cabin, true),
        };

        void OpenWorkshopPart(string id)
        {
            switch (id)
            {
                case "tyres": SelectFitTab(1); break;
                case "spoilers": SelectFitTab(2); break;
                case "fx": SelectFitTab(DriftFxTab); break;
                default: Go("driver"); break;
            }
        }

        static string WorkshopFocus => (CatalogueView ? "cat-" : "pin-") + WorkshopParts[0].id;

        void SetWorkshopView(bool catalogue)
        {
            PlayerPrefs.SetInt(WorkshopViewKey, catalogue ? 1 : 0);
            RefreshCar(catalogue ? "view-catalogue" : "view-map");
        }

        Button PartCard(VisualElement host, WorkshopPart part, string prefix, string classes)
        {
            var card = AddButton(host, "", () => OpenWorkshopPart(part.id), prefix + part.id);
            foreach (var cls in classes.Split(' ')) card.AddToClassList(cls);
            var top = AddBox(card, "row between sf-wb-card-top");
            top.pickingMode = PickingMode.Ignore;
            AddLabel(top, part.title, "sf-wb-card-title");
            var arrow = new CornerArrow();
            top.Add(arrow);
            AddLabel(card, part.line, "stamp sf-wb-card-line");
            return card;
        }

        void DrawBodyMap(GameObject model)
        {
            var car = Car;
            bool catalogue = CatalogueView;
            bodyMap = AddBox(page, "sf-body-map");
            bodyMap.EnableInClassList("sf-wb-catalogue-open", catalogue);
            bodyMap.pickingMode = PickingMode.Ignore;

            var head = AddBox(bodyMap, "sf-wb-head");
            head.pickingMode = PickingMode.Ignore;
            AddLabel(head, (RaceCatalog.Instance.cars.IndexOf(car) + 1).ToString("00") + " / WORKSHOP", "stamp sf-wb-kicker");
            AddLabel(head, car.displayName.ToUpperInvariant(), "sf-wb-name");
            AddLabel(head, car.tier.ToString().ToUpperInvariant() + " / " + (RaceSession.Car == car ? "CURRENT CAR" : "IN YOUR GARAGE"), "stamp sf-wb-kicker");

            var toggle = AddBox(bodyMap, "row sf-wb-toggle");
            AddButton(toggle, "BODY MAP", () => SetWorkshopView(false), "view-map", !catalogue);
            AddButton(toggle, "CATALOGUE", () => SetWorkshopView(true), "view-catalogue", catalogue);

            pinLayer = AddBox(bodyMap, "sf-wb-pins");
            pinLayer.pickingMode = PickingMode.Ignore;
            pinLayer.generateVisualContent += DrawPinLines;
            bodyPins = null;
            if (!catalogue)
            {
                bodyPins = new BodyPin[WorkshopParts.Length];
                for (int i = 0; i < WorkshopParts.Length; i++)
                {
                    var part = WorkshopParts[i];
                    var pin = new BodyPin { anchor = part.anchor, above = part.above };
                    pin.dot = AddBox(pinLayer, "sf-wb-pin-dot");
                    pin.dot.pickingMode = PickingMode.Ignore;
                    pin.card = PartCard(pinLayer, part, "pin-", "sf-wb-card sf-wb-pin");
                    bodyPins[i] = pin;
                }
            }
            else
            {
                var shelf = AddBox(bodyMap, "sf-wb-catalogue");
                AddLabel(shelf, "SHOWROOM CATALOGUE", "sf-wb-catalogue-title");
                var row = AddBox(shelf, "row sf-wb-catalogue-row");
                foreach (var part in WorkshopParts) PartCard(row, part, "cat-", "sf-wb-card sf-wb-shelf-card");
            }

            var foot = AddBox(bodyMap, "row between sf-wb-foot");
            foot.pickingMode = PickingMode.Ignore;
            AddButton(foot, "‹  CHANGE CAR", () => SelectFitTab(0), "change-car").AddToClassList("sf-wb-change");
            AddLabel(foot, "CAR PREVIEW", "stamp sf-wb-preview");

            UpdateBodyMapPins();
            pinLayer.RegisterCallback<GeometryChangedEvent>(_ => UpdateBodyMapPins());
        }

        void LateUpdate()
        {
            if (initialized && screen == "car" && fitTab == BodyMapTab) UpdateBodyMapPins();
        }

        readonly List<BodyPin> pinRow = new List<BodyPin>();

        // Cards sit in two rows, one above the car and one below, ordered by where their part is so the lead
        // lines never cross, and pushed apart so no two cards overlap. Lines are drawn as elbows (DrawPinLines).
        void UpdateBodyMapPins()
        {
            if (pinLayer == null || bodyPins == null || showroom == null || !float.IsFinite(pinLayer.layout.width)) return;
            var area = pinLayer.worldBound;
            var document = desk.panel.visualTree.worldBound;
            if (area.width < 300f || area.height < 200f) return;
            foreach (var pin in bodyPins)
            {
                pin.shown = showroom.AnchorPoint(pin.anchor, out var point);
                pin.card.style.display = pin.dot.style.display = pin.shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (pin.shown)
                    pin.at = new Vector2(document.x + document.width * point.x - area.x, document.y + document.height * point.y - area.y);
            }
            PlaceRow(true, area);
            PlaceRow(false, area);
            foreach (var pin in bodyPins)
            {
                if (!pin.shown) continue;
                pin.card.style.left = pin.rect.x;
                pin.card.style.top = pin.rect.y;
                pin.dot.style.left = pin.at.x - 9f;
                pin.dot.style.top = pin.at.y - 9f;
            }
            pinLayer.MarkDirtyRepaint();
        }

        void PlaceRow(bool above, Rect area)
        {
            pinRow.Clear();
            foreach (var pin in bodyPins) if (pin.shown && pin.above == above) pinRow.Add(pin);
            if (pinRow.Count == 0) return;
            pinRow.Sort((a, b) => a.at.x.CompareTo(b.at.x));
            float edge = 12f;
            foreach (var pin in pinRow)
            {
                float w = pin.card.layout.width > 0f ? pin.card.layout.width : 300f;
                float h = pin.card.layout.height > 0f ? pin.card.layout.height : 96f;
                float left = Mathf.Max(pin.at.x - w * .5f, edge);
                float top = above ? pin.at.y - PinLeadAbove - h : pin.at.y + PinLeadBelow;
                pin.rect = new Rect(left, Mathf.Clamp(top, 8f, area.height - h - 8f), w, h);
                edge = left + w + PinGap;
            }
            // Ran off the right edge: slide the whole row back in.
            float over = pinRow[pinRow.Count - 1].rect.xMax - (area.width - 12f);
            if (over > 0f) foreach (var pin in pinRow) pin.rect.x -= over;
        }

        void DrawPinLines(MeshGenerationContext ctx)
        {
            if (bodyPins == null) return;
            var pen = ctx.painter2D;
            pen.strokeColor = pinLine;
            pen.lineWidth = 4f;
            pen.lineJoin = LineJoin.Miter;
            foreach (var pin in bodyPins)
            {
                if (!pin.shown) continue;
                var r = pin.rect;
                float cardY = pin.above ? r.yMax : r.yMin;
                float cardX = Mathf.Clamp(pin.at.x, r.xMin + 24f, r.xMax - 24f);
                float bend = Mathf.Lerp(pin.at.y, cardY, .5f);
                pen.BeginPath();
                pen.MoveTo(pin.at);
                pen.LineTo(new Vector2(pin.at.x, bend));
                pen.LineTo(new Vector2(cardX, bend));
                pen.LineTo(new Vector2(cardX, cardY));
                pen.Stroke();
            }
        }

        static readonly Color pinLine = new Color(.859f, .984f, .337f); // --sf-lime

        /// <summary>The small "open" arrow in a workshop card's corner, drawn so any font works.</summary>
        sealed class CornerArrow : VisualElement
        {
            internal CornerArrow()
            {
                AddToClassList("sf-wb-arrow");
                pickingMode = PickingMode.Ignore;
                generateVisualContent += ctx =>
                {
                    var r = contentRect;
                    var pen = ctx.painter2D;
                    pen.strokeColor = resolvedStyle.color;
                    pen.lineWidth = 3f;
                    pen.lineCap = LineCap.Round;
                    pen.BeginPath();
                    pen.MoveTo(new Vector2(r.xMin + 3f, r.yMax - 3f));
                    pen.LineTo(new Vector2(r.xMax - 3f, r.yMin + 3f));
                    pen.MoveTo(new Vector2(r.xMax - r.width * .55f, r.yMin + 3f));
                    pen.LineTo(new Vector2(r.xMax - 3f, r.yMin + 3f));
                    pen.LineTo(new Vector2(r.xMax - 3f, r.yMin + r.height * .55f));
                    pen.Stroke();
                };
                RegisterCallback<CustomStyleResolvedEvent>(_ => MarkDirtyRepaint());
            }
        }

        /// <summary>
        /// Car Setup wizard preview (Play mode): puts a car on a garage screen, owned or not, so its showroom camera
        /// can be tuned live. Tabs: 0 Collection, 1 Tyres, 2 Spoilers, 3 Tyre FX, 4 Body Map.
        /// </summary>
        public void PreviewGarage(int index, int tab)
        {
            var cars = RaceCatalog.Instance?.cars;
            if (cars == null || index < 0 || index >= cars.Count) return;
            if (screen != "car") Go("car");
            RefreshCar("checkout", () => { carIndex = index; fitTab = Mathf.Clamp(tab, 0, FitNames.Length - 1); part = null; fxStyle = null; });
        }

        void SelectFitTab(int tab)
        {
            var cars = RaceCatalog.Instance?.cars;
            if (cars == null || cars.Count == 0 || tab < 0 || tab >= FitNames.Length) return;
            if (tab != 0 && !PlayerProfile.OwnsCar(Car)) return;
            string focus = tab == BodyMapTab ? WorkshopFocus : "fit-" + tab;
            if (tab == fitTab) { FocusFirst(page, focus); return; }
            RefreshCar(focus, () =>
            {
                fitTab = tab;
                part = null;
                fxStyle = null;
            });
        }

        static PartCatalog.Part FittedPart(RaceCatalog.Car car, PartCatalog.Slot slot)
            => PartCatalog.Instance?.Find(slot, PlayerProfile.Fitted(car, slot));

        static int Handling(RaceCatalog.Car car, PartCatalog.Part replacement = null)
        {
            var tyres = replacement?.slot == PartCatalog.Slot.Tyres ? replacement : FittedPart(car, PartCatalog.Slot.Tyres);
            var spoiler = replacement?.slot == PartCatalog.Slot.Spoiler ? replacement : FittedPart(car, PartCatalog.Slot.Spoiler);
            return Mathf.Min(10, car.handling + (tyres?.handlingBonus ?? 0) + (spoiler?.handlingBonus ?? 0));
        }

        static string PartImpact(RaceCatalog.Car car, PartCatalog.Part candidate, bool includeTotals = false)
        {
            var current = FittedPart(car, candidate.slot);
            if (current?.id == candidate.id) return "CURRENT SETUP";
            var changes = new List<string>();
            int before = Handling(car);
            int after = Handling(car, candidate);
            if (before != after)
            {
                string gain = (after - before).ToString("+0;-0");
                changes.Add(includeTotals ? $"HANDLING {before}/10 → {after}/10 ({gain})" : $"{gain} HANDLING");
            }
            if (candidate.slot == PartCatalog.Slot.Tyres && candidate.driftStep != (current?.driftStep ?? 0))
                changes.Add(candidate.driftStep < (current?.driftStep ?? 0) ? "TIDIER TYRE DRIFT" : "LOOSER TYRE DRIFT");
            if (candidate.slot == PartCatalog.Slot.Spoiler)
            {
                float downforce = candidate.downforce - (current?.downforce ?? 0f);
                if (!Mathf.Approximately(downforce, 0f)) changes.Add(downforce.ToString("+0.0;-0.0") + " DOWNFORCE");
            }
            return changes.Count == 0 ? "SAME DRIVING STATS" : string.Join(includeTotals ? "\n" : "  ·  ", changes);
        }

        void DrawCarRatings(VisualElement host, RaceCatalog.Car car, VisualElement tabsHost = null)
        {
            var combat = car.prefab != null ? car.prefab.GetComponent<CarCombat>() : null;
            int toughness = Mathf.RoundToInt(Mathf.Clamp01((2f - (combat?.armour ?? 1f)) / 1.7f) * 10f);
            int shove = Mathf.RoundToInt(Mathf.Clamp01(((combat?.shove ?? 1f) - .5f) / 1.5f) * 10f);
            string[] labels = { "SPEED", "ACCELERATION", "HANDLING", "BOOST", "TOUGHNESS", "SHOVE" };
            int[] ratings = { car.topSpeed, car.acceleration, Handling(car), car.boost, toughness, shove };
            bool bars = PlayerPrefs.GetInt(GarageChartKey, 0) != 0;
            var choices = AddBox(tabsHost ?? host, "row sf-chart-tabs");
            AddButton(choices, "Hexagon", () => SetCarChart(false), "chart-hexagon", !bars);
            AddButton(choices, "Bars", () => SetCarChart(true), "chart-bars", bars);
            if (bars)
            {
                var rows = AddBox(host, "sf-chart-bars");
                for (int i = 0; i < labels.Length; i++) StatCell(rows, labels[i], ratings[i] + "/10", ratings[i] / 10f);
            }
            else
            {
                var scores = Array.ConvertAll(ratings, rating => rating / 10f);
                host.Add(new CarStatChart(scores));
            }
        }

        void SetCarChart(bool bars)
        {
            PlayerPrefs.SetInt(GarageChartKey, bars ? 1 : 0);
            RefreshCar(bars ? "chart-bars" : "chart-hexagon");
        }

        void DrawDriver()
        {
            var catalog = DriverCatalog.Instance;
            if (catalog == null) return;
            var body = DriverProfile.Body;
            showroom?.FrameGarage();
            if (showroom != null) { showroom.PreviewLensScale = 1.2f; showroom.ScreenShift = new Vector2(.02f, .1f); showroom.CloseUpLift = 0f; } // the wardrobe drawer covers the lower screen
            if (showroom != null && (showroom.ShownDriver == null || shownBody != body))
            {
                showroom.ShowDriver(catalog.Body(body));
                shownBody = body;
            }
            SetPreview(page.Q("stage"), (body == DriverBody.BodyA ? "Body A" : "Body B") + " / Live fitting");
            SelectGarageTab(page, false);
            var styles = catalog.Styles(body, driverSlot);
            if (DriverCatalog.Optional(driverSlot)) styles.Insert(0, new List<DriverCatalog.Item>());
            driverStyle = Mathf.Clamp(driverStyle, 0, Mathf.Max(0, styles.Count - 1));
            var variants = styles.Count == 0 ? null : styles[driverStyle];
            colour = Mathf.Clamp(colour, 0, Mathf.Max(0, (variants?.Count ?? 0) - 1));
            var item = variants != null && variants.Count > 0 ? variants[colour] : null;
            if (showroom?.ShownDriver != null) DriverLook.Apply(showroom.ShownDriver, body, driverSlot, item);

            // Built fresh in the garage v2 layout: head and toggles top left, the driver on stage, the wardrobe
            // drawer underneath with the options left and the receipt right. The old panels stay hidden.
            foreach (var old in new[] { "spec", "stats", "tool-left", "categories", "tool-mid", "tool-right" }) Clear(page, old);
            ClearScroll(page, "items");
            page.AddToClassList("sf-garage-v2");
            driverRoot?.RemoveFromHierarchy();
            driverRoot = AddBox(page, "sf-body-map sf-garage sf-driver");
            driverRoot.pickingMode = PickingMode.Ignore;
            var root = driverRoot;
            GarageHead(root, "DRIVER / WARDROBE", DriverPanel.SlotTitle(driverSlot),
                (body == DriverBody.BodyA ? "BODY A" : "BODY B") + " / LIVE FITTING");
            var toggles = AddBox(root, "row sf-d-toggles");
            var view = AddBox(toggles, "row sf-wb-toggle");
            AddButton(view, "CAR", () => { fitTab = BodyMapTab; Go("car"); }, "view-car", false);
            AddButton(view, "DRIVER", () => { }, "view-driver", true);
            var bodies = AddBox(toggles, "row sf-wb-toggle");
            foreach (DriverBody option in Enum.GetValues(typeof(DriverBody)))
            {
                var next = option;
                AddButton(bodies, option == DriverBody.BodyA ? "BODY A" : "BODY B", () =>
                {
                    DriverProfile.Body = next;
                    PickSlot(driverSlot, "body-" + next);
                }, "body-" + option, body == option);
            }

            var foot = AddBox(root, "row between sf-g-stage-foot");
            foot.pickingMode = PickingMode.Ignore;
            AddButton(foot, "‹  BACK TO WORKSHOP", () => { fitTab = BodyMapTab; Go("car"); }, "change-car").AddToClassList("sf-wb-change");
            AddLabel(foot, "LIVE FITTING / " + DriverPanel.SlotTitle(driverSlot).ToUpperInvariant(), "stamp sf-wb-preview");

            var drawer = AddBox(root, "row sf-g-drawer");
            var deskBox = AddBox(drawer, "sf-g-desk");
            var groups = AddBox(deskBox, "row sf-d-groups");
            var group = DriverCatalog.GroupOf(driverSlot);
            void Group(string name, Action pick, bool on) => AddButton(groups, name.ToUpperInvariant(), pick, "group-" + name, on).AddToClassList("sf-g-tier");
            Group("Top", () => PickGroup(DriverGroup.Top), group == DriverGroup.Top);
            Group("Bottom", () => PickGroup(DriverGroup.Bottom), group == DriverGroup.Bottom);
            Group("Accessories", () => PickGroup(DriverGroup.Accessories), group == DriverGroup.Accessories && driverSlot != DriverSlot.Gloves);
            Group("Gloves", () => PickSlot(DriverSlot.Gloves, "group-Gloves"), driverSlot == DriverSlot.Gloves);
            if (driverSlot != DriverSlot.Gloves)
            {
                var slots = AddBox(deskBox, "row sf-d-slots");
                foreach (var slot in DriverCatalog.DisplayOrder)
                {
                    if (slot == DriverSlot.Gloves || !catalog.Has(body, slot) || DriverCatalog.GroupOf(slot) != group) continue;
                    var selected = slot;
                    AddButton(slots, DriverPanel.SlotTitle(slot).ToUpperInvariant(), () => PickSlot(selected, "slot-" + selected), "slot-" + slot, slot == driverSlot)
                        .AddToClassList("sf-d-slot");
                }
            }
            var grid = new ScrollView(ScrollViewMode.Vertical)
            {
                horizontalScrollerVisibility = ScrollerVisibility.Hidden,
                verticalScrollerVisibility = ScrollerVisibility.Hidden
            };
            grid.AddToClassList("sf-g-items");
            deskBox.Add(grid);
            for (int i = 0; i < styles.Count; i++)
            {
                int index = i;
                var entry = styles[i].Count > 0 ? styles[i][0] : null;
                bool wearing = entry != null && styles[i].Exists(x => x.id == DriverProfile.Worn(body, driverSlot));
                string price = wearing ? "WORN" : entry == null ? "BARE" : DriverProfile.Owns(entry) ? "OWNED" : Money(entry.price);
                var tile = AddButton(grid.contentContainer, "", () => RefreshDriver("wear-" + index, () => { driverStyle = index; colour = 0; }), "wear-" + i, i == driverStyle);
                tile.AddToClassList("sf-g-item");
                tile.AddToClassList("sf-d-item");
                var pic = AddBox(tile, "sf-d-item-pic");
                pic.pickingMode = PickingMode.Ignore;
                if (entry?.icon != null) SetPicture(pic, entry.icon);
                var words = AddBox(tile, "sf-d-item-words");
                words.pickingMode = PickingMode.Ignore;
                AddLabel(words, (entry?.displayName ?? "None").ToUpperInvariant(), "sf-g-item-title");
                AddLabel(words, price, "stamp sf-g-item-price");
            }

            var receipt = AddBox(drawer, "sf-g-receipt");
            AddLabel(receipt, (item?.displayName ?? "None").ToUpperInvariant(), "sf-g-receipt-name");
            DriverProfile.Lean(body, out int gloss, out int grit, driverSlot, item);
            int votes = gloss + grit;
            int glossPercent = votes == 0 ? 50 : Mathf.RoundToInt(100f * gloss / votes);
            var read = AddBox(receipt, "sf-g-setup");
            AddLabel(read, "FIT READ / " + (item?.tag.ToString().ToUpperInvariant() ?? "NEUTRAL"), "stamp sf-g-setup-title");
            var lean = AddBox(read, "row sf-d-lean");
            lean.pickingMode = PickingMode.Ignore;
            var glossBar = AddBox(lean, "sf-d-gloss");
            glossBar.style.flexGrow = Mathf.Max(1, glossPercent);
            var gritBar = AddBox(lean, "sf-d-grit");
            gritBar.style.flexGrow = Mathf.Max(1, 100 - glossPercent);
            var split = AddBox(read, "row between");
            AddLabel(split, "GLOSS " + glossPercent + "%", "stamp sf-d-gloss-text");
            AddLabel(split, "GRIT " + (100 - glossPercent) + "%", "stamp sf-d-grit-text");
            if (variants != null && variants.Count > 1)
            {
                var swatchRow = AddBox(receipt, "row sf-d-swatches");
                AddLabel(swatchRow, "COLOUR", "stamp sf-g-setup-title sf-d-swatch-label");
                for (int i = 0; i < variants.Count; i++)
                {
                    int index = i;
                    AddSwatch(swatchRow, "Colourway " + (i + 1), variants[i].swatch, i == colour,
                        () => RefreshDriver("colour-" + index, () => colour = index), "colour-" + i);
                }
            }
            bool worn = DriverProfile.Worn(body, driverSlot) == (item?.id ?? "");
            bool owned = item == null || DriverProfile.Owns(item);
            ReceiptRow(receipt, "Price", worn ? "Worn" : item == null ? "Free" : owned ? "Owned" : Money(item.price), true);
            ReceiptRow(receipt, "Balance", Money(PlayerProfile.Hype), true);
            ReceiptAction(receipt, worn ? "WORN" : owned ? "WEAR" : "BUY & WEAR", () =>
            {
                if (!DriverProfile.Buy(item)) return;
                DriverProfile.Wear(body, driverSlot, item);
                MenuSounds.Confirm();
                RefreshDriver("wear-" + driverStyle);
            }, !worn && (owned || PlayerProfile.Hype >= item.price));
        }

        VisualElement driverRoot;

        void PickGroup(DriverGroup group) => PickSlot(group == DriverGroup.Top ? DriverSlot.Torso :
            group == DriverGroup.Bottom ? DriverSlot.Pants : DriverSlot.Glasses, "group-" + group);

        void PickSlot(DriverSlot slot, string id)
        {
            RefreshDriver(id, () =>
            {
                driverSlot = slot;
                driverStyle = colour = 0;
                var catalog = DriverCatalog.Instance;
                var body = DriverProfile.Body;
                var worn = DriverProfile.Worn(body, slot);
                var styles = catalog.Styles(body, slot);
                int index = styles.FindIndex(x => x.Exists(y => y.id == worn));
                if (index < 0) return;
                driverStyle = index + (DriverCatalog.Optional(slot) ? 1 : 0);
                colour = styles[index].FindIndex(x => x.id == worn);
            });
        }

        void SelectGarageTab(VisualElement host, bool car)
        {
            host.Q("tab-car").EnableInClassList("selected", car);
            host.Q("tab-driver").EnableInClassList("selected", !car);
        }

        void Checkout(VisualElement host, string price, string label, Action confirm, bool allowed)
        {
            var line = AddBox(host, "row between");
            AddLabel(line, price, "amount");
            AddButton(line, label, confirm, "checkout", primary: true).SetEnabled(allowed);
            AddLabel(host, "BALANCE " + Money(PlayerProfile.Hype), "micro");
        }

        Button AddSwatch(VisualElement host, string name, Color tint, bool selected, Action command, string id)
        {
            var button = AddButton(host, "", command, id, selected);
            button.AddToClassList("swatch");
            button.style.backgroundColor = tint;
            button.tooltip = name;
            return button;
        }

        void RefreshCar(string focus, Action change = null)
        {
            change?.Invoke();
            DrawCar();
            FocusFirst(page, focus);
        }

        void RefreshDriver(string focus, Action change = null)
        {
            change?.Invoke();
            DrawDriver();
            FocusFirst(page, focus);
        }

        static string TicketText(string title, string sub) => title + "\n" + sub;

        /// <summary>One reading in the stats band: name, big number, thin bar.</summary>
        void StatCell(VisualElement host, string name, string reading, float fill)
        {
            var cell = AddBox(host, "stat-cell");
            AddLabel(cell, name, "stamp stat-name");
            TitleFont(AddLabel(cell, reading, "stat-read"));
            var bar = AddBox(cell, "meter");
            AddBox(bar, "meter-fill").style.width = Length.Percent(Mathf.Clamp01(fill) * 100f);
        }

        /// <summary>A car picture across the top of a strip card.</summary>
        static void Thumb(Button card, Sprite sprite)
        {
            if (sprite == null) return;
            var pic = new VisualElement { pickingMode = PickingMode.Ignore };
            pic.AddToClassList("card-thumb");
            SetPicture(pic, sprite);
            card.Add(pic);
            card.AddToClassList("has-thumbnail");
        }
        void Stat(VisualElement host, string label, int value) => Meter(host, label, value + "/10", value / 10f);

        static VisualElement Clear(VisualElement host, string name)
        {
            var node = host.Q(name);
            node.Clear();
            return node;
        }

        static VisualElement ClearScroll(VisualElement host, string name)
        {
            var scroll = host.Q<ScrollView>(name);
            scroll.Clear();
            return scroll.contentContainer;
        }
    }
}
