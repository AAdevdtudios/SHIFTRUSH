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
        RaceCatalog.Car Car => RaceCatalog.Instance.cars[carIndex];
        PartCatalog.Slot PartSlot => fitTab == 1 ? PartCatalog.Slot.Tyres : PartCatalog.Slot.Spoiler;

        void DrawCar()
        {
            var catalog = RaceCatalog.Instance;
            if (catalog == null || catalog.cars.Count == 0) return;
            carIndex = Mathf.Clamp(carIndex, 0, catalog.cars.Count - 1);
            var car = Car;
            bool owned = PlayerProfile.OwnsCar(car);
            bool shopping = fitTab != 0;
            showroom?.FrameGarage();
            if (showroom != null)
            {
                showroom.PreviewLensScale = shopping ? 1.35f : .98f; // full screen: the part close-ups need a wider lens
                if (showroom.ShownCar != car) showroom.Show(car);
            }
            var model = showroom?.ShownModel;
            var parts = PartCatalog.Instance;
            List<PartCatalog.Part> compatible = null;
            if (shopping && parts != null)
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
            showroom?.FramePart(fitTab - 1);
            SetPreview(page.Q("stage"), shopping ? (fitTab == 1 ? "Rear wheel / " : "Rear deck / ") + part?.displayName
                : car.displayName + " / Workshop");
            SelectGarageTab(page, true);

            var details = Clear(page, "spec");
            var stats = Clear(page, "stats");
            stats.style.display = shopping ? DisplayStyle.None : DisplayStyle.Flex;
            details.EnableInClassList("compact", shopping);
            var tools = Clear(page, "tool-left");
            var categories = Clear(page, "categories");
            var list = ClearScroll(page, "items");
            AddLabel(tools, "FITTING BAY", "stamp");
            var tabs = AddBox(tools, "row tabs");
            string[] names = { "Overview", "Tyres", "Spoilers" };
            for (int i = 0; i < names.Length; i++)
            {
                int next = i;
                AddButton(tabs, names[i], () => RefreshCar("fit-" + next, () => { fitTab = next; part = null; }), "fit-" + i, fitTab == i);
            }
            // Which room the car stands in: the daylight Workshop or the Night Garage (remembered).
            var rooms = VFX.GarageRooms.Instance;
            if (!shopping && rooms != null && rooms.rooms.Length > 1)
            {
                AddLabel(tools, "ROOM", "stamp");
                var roomTabs = AddBox(tools, "row tabs");
                for (int i = 0; i < rooms.rooms.Length; i++)
                {
                    int room = i;
                    AddButton(roomTabs, rooms.rooms[i].name, () => RefreshCar("room-" + room, () => rooms.Choose(room)), "room-" + i, rooms.Current == i);
                }
            }
            var paintControls = Clear(page, "tool-mid");
            AddLabel(paintControls, "PAINT", "stamp");
            var palette = AddBox(paintControls, "row tabs");
            bool canPaint = model != null && CarPaint.Supports(model);
            for (int i = 0; i < CarPaint.Names.Length; i++)
            {
                int swatch = i;
                var button = AddSwatch(palette, CarPaint.Names[i], CarPaint.Colours[i], i == CarPaint.Choice(car), () =>
                {
                    CarPaint.Choose(Car, swatch);
                    RefreshCar("paint-" + swatch);
                }, "paint-" + i);
                button.SetEnabled(owned && canPaint);
            }
            var checkout = Clear(page, "tool-right");
            if (!shopping)
            {
                // The name card, bottom right.
                Heading(details, car.tier + " / " + (carIndex + 1).ToString("00") + " OF " + catalog.cars.Count, car.displayName);
                AddLabel(details, CarTypes.Name(car.type) + (owned ? "  /  OWNED" : ""));
                // The stats band, bottom left: big readings, thin bars.
                var combat = car.prefab != null ? car.prefab.GetComponent<CarCombat>() : null;
                float armour = combat != null ? combat.armour : 1f, shove = combat != null ? combat.shove : 1f;
                StatCell(stats, "TOP SPEED", car.topSpeed.ToString("0.0"), car.topSpeed / 10f);
                StatCell(stats, "ACCELERATION", car.acceleration.ToString("0.0"), car.acceleration / 10f);
                StatCell(stats, "HANDLING", car.handling.ToString("0.0"), car.handling / 10f);
                StatCell(stats, "BOOST", car.boost.ToString("0.0"), car.boost / 10f);
                StatCell(stats, "TOUGHNESS", (1f / Mathf.Max(0.1f, armour)).ToString("0.0") + "×", (1.6f - armour) / 1.2f);
                StatCell(stats, "SHOVE", shove.ToString("0.0") + "×", shove / 2f);
                // Tier jumps above the strip, then every car in garage order, a tier tag before each group.
                foreach (CarTier tier in Enum.GetValues(typeof(CarTier)))
                {
                    var index = catalog.cars.FindIndex(x => x.tier == tier);
                    if (index >= 0)
                        AddButton(categories, tier.ToString().ToUpperInvariant(), () => RefreshCar("car-" + index, () => carIndex = index), "tier-" + tier, car.tier == tier);
                }
                CarTier? lastTier = null;
                for (int i = 0; i < catalog.cars.Count; i++)
                {
                    var entry = catalog.cars[i];
                    if (lastTier != entry.tier) { AddLabel(list, entry.tier.ToString().ToUpperInvariant(), "stamp tier-divider"); lastTier = entry.tier; }
                    int index = i;
                    var card = AddButton(list, TicketText(entry.displayName, PlayerProfile.CarTag(entry, Money)),
                        () => RefreshCar("car-" + index, () => carIndex = index), "car-" + i, i == carIndex);
                    Thumb(card, entry.thumbnail);
                }
                Checkout(checkout, PlayerProfile.CarTag(car, Money), owned ? "Select car" : car.RivalOnly ? "Win it in story" : "Buy car", () =>
                {
                    if (!owned && !PlayerProfile.BuyCar(car)) return;
                    RaceSession.CarIndex = carIndex;
                    MenuSounds.Confirm();
                    if (owned) Go(garageReturn);
                    else RefreshCar("checkout");
                }, owned || (!car.RivalOnly && PlayerProfile.Hype >= car.price));
                return;
            }
            AddLabel(categories, fitTab == 1 ? "TYRE RACK" : "SPOILER RACK", "stamp");
            if (compatible != null)
            {
                foreach (var entry in compatible)
                {
                    bool equipped = PlayerProfile.Fitted(car, PartSlot) == entry.id;
                    bool hasPart = PlayerProfile.OwnsPart(car, entry);
                    AddButton(list, TicketText(entry.displayName, equipped ? "FITTED" : hasPart ? "OWNED" : Money(entry.price)),
                        () => RefreshCar("part-" + entry.id, () => part = entry), "part-" + entry.id, part == entry);
                }
            }
            if (part == null)
            {
                Heading(details, car.displayName, "No parts available");
                return;
            }
            bool fitted = PlayerProfile.Fitted(car, PartSlot) == part.id;
            bool partOwned = PlayerProfile.OwnsPart(car, part);
            int cost = partOwned ? 0 : part.price;
            Heading(details, car.displayName + " / " + names[fitTab], part.displayName);
            TitleFont(AddLabel(details, Money(cost), "part-price"));
            AddLabel(details, fitted ? "FITTED" : partOwned ? "OWNED" : "AVAILABLE TO BUY", "stamp");
            AddLabel(details, part.line);
            if (!owned) AddLabel(details, "Buy this car before fitting parts.");
            Checkout(checkout, Money(cost), fitted ? "Fitted" : partOwned ? "Fit part" : "Buy & fit", () =>
            {
                if (!owned || !PlayerProfile.BuyPart(car, part)) return;
                PlayerProfile.Fit(car, part);
                MenuSounds.Confirm();
                RefreshCar("part-" + part.id);
            }, owned && !fitted && PlayerProfile.Hype >= cost);
        }

        void DrawDriver()
        {
            var catalog = DriverCatalog.Instance;
            if (catalog == null) return;
            var body = DriverProfile.Body;
            showroom?.FrameGarage();
            if (showroom != null) showroom.PreviewLensScale = .78f;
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

            var categories = Clear(page, "categories");
            AddButton(categories, "Top", () => PickGroup(DriverGroup.Top), "group-Top",
                DriverCatalog.GroupOf(driverSlot) == DriverGroup.Top);
            AddButton(categories, "Bottom", () => PickGroup(DriverGroup.Bottom), "group-Bottom",
                DriverCatalog.GroupOf(driverSlot) == DriverGroup.Bottom);
            AddButton(categories, "Accessories", () => PickGroup(DriverGroup.Accessories), "group-Accessories",
                DriverCatalog.GroupOf(driverSlot) == DriverGroup.Accessories && driverSlot != DriverSlot.Gloves);
            AddButton(categories, "Gloves", () => PickSlot(DriverSlot.Gloves, "group-Gloves"), "group-Gloves", driverSlot == DriverSlot.Gloves);

            var list = ClearScroll(page, "items");
            if (driverSlot != DriverSlot.Gloves)
            {
                var slots = categories;
                var group = DriverCatalog.GroupOf(driverSlot);
                foreach (var slot in DriverCatalog.DisplayOrder)
                {
                    if (slot == DriverSlot.Gloves || !catalog.Has(body, slot) || DriverCatalog.GroupOf(slot) != group) continue;
                    var selected = slot;
                    AddButton(slots, DriverPanel.SlotTitle(slot), () => PickSlot(selected, "slot-" + selected), "slot-" + slot, slot == driverSlot);
                }
            }
            for (int i = 0; i < styles.Count; i++)
            {
                int index = i;
                var entry = styles[i].Count > 0 ? styles[i][0] : null;
                var ticket = AddButton(list, TicketText(entry?.displayName ?? "None", entry != null && !DriverProfile.Owns(entry) ? Money(entry.price) : "OWNED"),
                    () => RefreshDriver("wear-" + index, () => { driverStyle = index; colour = 0; }), "wear-" + i, i == driverStyle);
                if (entry?.icon != null)
                {
                    var icon = AddBox(ticket, "wardrobe-thumbnail");
                    SetPicture(icon, entry.icon);
                    icon.pickingMode = PickingMode.Ignore;
                    ticket.AddToClassList("has-thumbnail");
                }
            }
            var details = Clear(page, "spec");
            var driverStats = Clear(page, "stats");
            details.EnableInClassList("compact", true);
            driverStats.style.display = DisplayStyle.None;
            Heading(details, "Wardrobe / " + DriverPanel.SlotTitle(driverSlot), item?.displayName ?? "None");
            DriverProfile.Lean(body, out int gloss, out int grit, driverSlot, item);
            AddLabel(details, "FIT READ / " + (item?.tag.ToString().ToUpperInvariant() ?? "NEUTRAL"), "stamp");
            int votes = gloss + grit;
            int glossPercent = votes == 0 ? 50 : Mathf.RoundToInt(100f * gloss / votes);
            Meter(details, "GLOSS", glossPercent + "%", glossPercent / 100f);
            Meter(details, "GRIT", (100 - glossPercent) + "%", 1f - glossPercent / 100f);
            AddLabel(details, "The Feed reads what you wear.");
            var bodies = Clear(page, "tool-left");
            AddLabel(bodies, "BODY", "stamp");
            var choose = AddBox(bodies, "row tabs");
            foreach (DriverBody option in Enum.GetValues(typeof(DriverBody)))
            {
                var next = option;
                AddButton(choose, option == DriverBody.BodyA ? "Body A" : "Body B", () =>
                {
                    DriverProfile.Body = next;
                    PickSlot(driverSlot, "body-" + next);
                }, "body-" + option, body == option);
            }
            var swatches = Clear(page, "tool-mid");
            AddLabel(swatches, "COLOURWAYS", "stamp");
            var swatchRow = AddBox(swatches, "row tabs");
            if (variants != null)
                for (int i = 0; i < variants.Count; i++)
                {
                    int index = i;
                    AddSwatch(swatchRow, "Colourway " + (i + 1), variants[i].swatch, i == colour,
                        () => RefreshDriver("colour-" + index, () => colour = index), "colour-" + i);
                }
            bool worn = DriverProfile.Worn(body, driverSlot) == (item?.id ?? "");
            bool owned = DriverProfile.Owns(item);
            Checkout(Clear(page, "tool-right"), worn ? "WORN" : owned ? "OWNED" : Money(item.price),
                worn ? "Worn" : owned ? "Wear" : "Buy & wear", () =>
                {
                    if (!DriverProfile.Buy(item)) return;
                    DriverProfile.Wear(body, driverSlot, item);
                    MenuSounds.Confirm();
                    RefreshDriver("wear-" + driverStyle);
                }, !worn && (owned || PlayerProfile.Hype >= item.price));
        }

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
