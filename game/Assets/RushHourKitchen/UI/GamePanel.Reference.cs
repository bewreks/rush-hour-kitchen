using System;
using System.Linq;
using RHK.Application.Contracts;
using RHK.Core;
using RHK.Economy.Contracts;
using RHK.Kitchen.Contracts;
using RHK.Orders.Contracts;
using UnityEngine;
using UnityEngine.UIElements;

namespace RHK.UI
{
    public sealed partial class GamePanel
    {
        private Image inspectorArt;
        private Image Art(string key,string name,float width,float height)
        {
            var image=new Image {name=name,sprite=artwork.GetSprite(key),scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};image.AddToClassList("reference-art");image.style.width=width;image.style.height=height;if(key.StartsWith("icon.",StringComparison.Ordinal))image.tintColor=new Color(.286f,.2f,.149f);return image;
        }
        private void IconButton(Button button,string icon)
        {
            if(button==null||button.ClassListContains("illustrated-button"))return;
            IconBackground(button,"icon."+icon,20,9);button.AddToClassList("illustrated-button");
        }
        private void IconBackground(VisualElement element,string key,float size,float left)
        {
            // TextElement must remain childless so UIToolkit can measure its text.
            // A decorative background preserves auto width, wrapping and hit targets.
            var sprite=artwork.GetSprite(key);element.style.backgroundImage=new StyleBackground(sprite);
            float width=size,height=size;
            if(sprite!=null){float aspect=sprite.rect.width/sprite.rect.height;if(aspect>1)height=size/aspect;else width=size*aspect;}
            element.style.backgroundSize=new BackgroundSize(new Length(width,LengthUnit.Pixel),new Length(height,LengthUnit.Pixel));
            element.style.unityBackgroundImageTintColor=new Color(.286f,.2f,.149f);element.style.backgroundRepeat=new BackgroundRepeat(Repeat.NoRepeat,Repeat.NoRepeat);
            element.style.backgroundPositionX=new BackgroundPosition(BackgroundPositionKeyword.Left,new Length(left+(size-width)/2,LengthUnit.Pixel));
            element.style.backgroundPositionY=new BackgroundPosition(BackgroundPositionKeyword.Center);
        }
        private void ReferenceButtons()
        {
            foreach(var button in screen.Query<Button>().ToList())
            {
                string name=button.name??"";
                if(name=="continue-game"||name=="start-shift"||name=="buy-cart"||name=="next-menu"||name=="confirm-advance"||name=="open-upgrades"||name=="restore-backup")button.AddToClassList("primary");
                if(name.Contains("settings"))IconButton(button,"gear");else if(name.Contains("retry")||name.Contains("replay")||name.Contains("reset"))IconButton(button,"reset");
                else if(name=="continue-game"||name=="start-shift")IconButton(button,"play");else if(name=="buy-cart"||name=="confirm-advance")IconButton(button,"coin");
                else if(name=="new-game")IconButton(button,"chef");else if(name.Contains("campaign"))IconButton(button,"chart");
                if(button.ClassListContains("primary"))button.style.unityBackgroundImageTintColor=new Color(1,.957f,.871f);
            }
        }
        private void ApplyReferencePresentation(GameSnapshot state)
        {
            inspectorArt=null;content.Add(new PaperGrain());
            if(state.Page==GamePage.MainMenu)ReferenceHome(state);
            else if(state.Page==GamePage.Menu)ReferenceMenu(state);
            else if(state.Page==GamePage.Shopping)ReferenceShopping(state);
            else if(state.Page==GamePage.Kitchen)ReferenceKitchen(state);
            else if(state.Page==GamePage.Service)ReferenceService(state);
            if(state.Page==GamePage.Menu||state.Page==GamePage.Shopping||state.Page==GamePage.Kitchen)ReferenceSteps(state);
            if(state.Page==GamePage.Upgrades)ReferenceUpgrades(state);
            if(state.Page==GamePage.Campaign)ReferenceCampaign(state);
            if(state.Page==GamePage.Results)ReferenceResultHero(state);
            if(state.Page==GamePage.Recovery)content.Insert(0,Art("icon.warning","recovery-symbol",48,48));
            IconBackground(hud,state.Page==GamePage.Service?"icon.clock":"icon.coin",22,8);hud.AddToClassList("illustrated-hud");
            if(state.Page==GamePage.Service)hud.style.unityBackgroundImageTintColor=new Color(1,.957f,.871f);
            ReferenceButtons();
            if(state.Page==GamePage.Menu||state.Page==GamePage.Shopping)
            {var condition=screen.Q("shift-condition");var side=screen.Q(state.Page==GamePage.Menu?"menu-forecast":"shopping-forecast");if(condition!=null&&side!=null){side.Add(condition);condition.AddToClassList("notice");}}
            else if(state.Page!=GamePage.Kitchen&&state.Page!=GamePage.Service&&state.Page!=GamePage.Recovery)
            {var condition=screen.Q("shift-condition");if(condition!=null)condition.style.display=DisplayStyle.None;}

        }
        private void ReferenceHome(GameSnapshot state)
        {
            var old=content.Q(className:"center-card");if(old==null)return;
            var buttons=old.Query<Button>().ToList();old.Clear();old.RemoveFromClassList("center-card");old.AddToClassList("home-layout");
            var copy=new VisualElement();copy.AddToClassList("home-copy");old.Add(copy);
            Text(copy,"ХОРОШИЙ ВЕЧЕР НАЧИНАЕТСЯ С ПЛАНА","eyebrow");copy.Add(Art("logo","home-logo",330,165));
            Text(copy,"Выберите меню, распределите работу и превратите маленькую кухню в слаженную команду.","home-intro");
            var homeActions=new VisualElement();homeActions.AddToClassList("home-actions");copy.Add(homeActions);
            var continuation=buttons.FirstOrDefault(b=>b.name=="continue-game");if(continuation!=null)homeActions.Add(continuation);
            foreach(var button in buttons.Where(b=>b!=continuation))homeActions.Add(button);
            AddButton(homeActions,"home-settings","Настройки",OpenSettings).style.marginBottom=0;var meta=Text(copy,"ОДИНОЧНАЯ ИГРА · АКТИВНАЯ ПАУЗА","home-meta");IconBackground(meta,"icon.leaf",15,0);meta.style.paddingLeft=22;
            var scene=new VisualElement();scene.AddToClassList("home-scene");old.Add(scene);var image=Art("home","home-diorama",600,480);image.style.width=Length.Percent(100);image.style.height=Length.Percent(100);scene.Add(image);
            var seal=new Label("ТВОЯ КУХНЯ\nТВОЙ ПЛАН СМЕНЫ");seal.AddToClassList("home-seal");IconBackground(seal,"icon.chef",24,0);seal.style.backgroundPositionX=new BackgroundPosition(BackgroundPositionKeyword.Center);seal.style.backgroundPositionY=new BackgroundPosition(BackgroundPositionKeyword.Top,new Length(14,LengthUnit.Pixel));seal.style.paddingTop=30;scene.Add(seal);
            LocalFooter(copy);Responsive(old,()=>{bool wide=screen.resolvedStyle.width>=1600;copy.style.width=wide?370:340;var logo=copy.Q<Image>("home-logo");logo.style.width=wide?360:330;logo.style.height=wide?180:165;});
        }
        private VisualElement ReferencePaper(VisualElement parent,string name)
        {var paper=new VisualElement{name=name};paper.AddToClassList("reference-paper");parent.Add(paper);return paper;}
        private void Responsive(VisualElement target,Action apply)
        {EventCallback<GeometryChangedEvent> callback=evt=>apply();target.RegisterCallback(callback);bindings.Own(()=>target.UnregisterCallback(callback));target.schedule.Execute(apply);}
        private void ReferenceColumns(VisualElement grid,int columns,float gap)
        {Responsive(grid,()=>{var children=grid.Children().ToArray();float width=Math.Max(0,Mathf.Floor((grid.contentRect.width-gap*(columns-1)-2)/columns));for(int i=0;i<children.Length;i++){children[i].style.minWidth=0;children[i].style.width=width;children[i].style.maxWidth=width;children[i].style.marginRight=i%columns==columns-1?0:gap;children[i].style.marginBottom=i/columns==(children.Length-1)/columns?0:gap;}});}
        private void LocalFooter(VisualElement parent)
        {var footer=new VisualElement();footer.AddToClassList("reference-footer");parent.Add(footer);footer.Add(feedback);footer.Add(actions);var old=screen.Q(className:"game-footer");if(old!=null)old.style.display=DisplayStyle.None;}

        private void ReferenceSteps(GameSnapshot state)
        {
            var tabs=new VisualElement {name="preparation-tabs"};tabs.AddToClassList("preparation-tabs");var header=screen.Q(className:"game-header");header.Insert(header.IndexOf(hud),tabs);
            var pages=new[]{GamePage.Menu,GamePage.Shopping,GamePage.Kitchen};var names=new[]{"Меню","Закупка","Кухня"};
            for(int i=0;i<pages.Length;i++){var page=pages[i];var button=AddButton(tabs,"step-"+page,(i+1)+"  "+names[i],()=>Send(new GameAction(GameActionKind.Navigate,page:page)));button.AddToClassList("step-tab");button.EnableInClassList("active",state.Page==page);}
        }
        private void ReferenceMenu(GameSnapshot state)
        {
            var frame=new VisualElement();frame.AddToClassList("reference-planning");content.Add(frame);
            var paper=ReferencePaper(frame,"menu-paper");paper.AddToClassList("menu-paper");
            var heading=new VisualElement();heading.AddToClassList("section-heading");paper.Add(heading);Text(heading,"Что будем готовить?","card-title");var selected=Text(heading,"","selection-pill");selected.name="menu-selection-count";
            var grid=new VisualElement();grid.AddToClassList("reference-grid");paper.Add(grid);
            var sidebar=new VisualElement();sidebar.AddToClassList("reference-side-column");frame.Add(sidebar);var side=ReferencePaper(sidebar,"menu-forecast");side.AddToClassList("reference-sidebar");
            Text(side,"Прогноз спроса","card-title");var forecastTotal=Text(side,"","card-detail");forecastTotal.name="forecast-total";var list=new VisualElement{name="forecast-list"};side.Add(list);Text(side,"Три блюда определяют нагрузку всей кухни.","card-detail");var warning=Text(sidebar,"","notice");warning.name="shared-stove-notice";
            foreach(var recipe in state.Recipes)
            {
                if(!recipeCards.TryGetValue(recipe.Id,out var card))continue;grid.Add(card);card.AddToClassList("recipe-card");
                card.Q<Label>("card-detail").style.display=DisplayStyle.None;
                var button=card.Q<Button>();button.AddToClassList("recipe-hit");card.Add(button);
                EventCallback<FocusInEvent> enter=evt=>card.AddToClassList("has-focus");EventCallback<FocusOutEvent> leave=evt=>card.RemoveFromClassList("has-focus");button.RegisterCallback(enter);button.RegisterCallback(leave);bindings.Own(()=>{button.UnregisterCallback(enter);button.UnregisterCallback(leave);});
                var top=new VisualElement();top.AddToClassList("recipe-art-row");card.Insert(0,top);top.Add(Art("dish."+recipe.Id,"recipe-art-"+recipe.Id,106,106));var price=Text(top,recipe.Price+" ◉\nСырьё "+recipe.Cost+" ◉","recipe-price");price.name="recipe-price-"+recipe.Id;price.style.whiteSpace=WhiteSpace.Normal;price.style.flexGrow=1;price.style.flexShrink=1;price.style.flexBasis=0;price.style.minWidth=0;
                var mark=Text(card,"✓","selection-mark");mark.name="recipe-mark-"+recipe.Id;mark.pickingMode=PickingMode.Ignore;
                var operations=new VisualElement{name="recipe-operations-"+recipe.Id};operations.AddToClassList("recipe-stats");card.Insert(card.IndexOf(button),operations);
                foreach(var kind in new[]{StationKind.Prep,StationKind.Stove,StationKind.Assembly})
                {var cell=new VisualElement();cell.AddToClassList("recipe-stat");operations.Add(cell);cell.Add(Art("icon."+(kind==StationKind.Prep?"knife":kind==StationKind.Stove?"pot":"plate"),"operation-icon",16,16));var operation=recipe.Operations.FirstOrDefault(o=>o.Station==kind);Text(cell,operation==null?"—":operation.BaseTicks/10f+" с","stat-value");}
                card.Q("card-content").style.display=DisplayStyle.None;
            }
            ReferenceColumns(grid,3,15);LocalFooter(paper);
        }

        private void ReferenceShopping(GameSnapshot state)
        {
            var rows=content.Children().Where(e=>e.ClassListContains("shopping-row")).ToArray();var frame=new VisualElement();frame.AddToClassList("reference-planning");content.Add(frame);
            var table=ReferencePaper(frame,"shopping-table");table.AddToClassList("shopping-table");Text(table,"ПРОДУКТЫ НА СМЕНУ","table-caption");
            var headings=new VisualElement();headings.AddToClassList("shopping-table-head");table.Add(headings);Text(headings,"Продукт","ingredient-heading");Text(headings,"Цена","unit-price");Text(headings,"Количество","quantity-heading");Text(headings,"Сумма","line-total");
            var sidebar=new VisualElement();sidebar.AddToClassList("reference-side-column");frame.Add(sidebar);var side=ReferencePaper(sidebar,"shopping-forecast");side.AddToClassList("reference-sidebar");Text(side,"Закупка на смену","card-title");var total=Text(side,"","shopping-total");total.name="shopping-total";var remaining=Text(side,"","notice");remaining.name="shopping-remaining";
            var forecast=screen.Q<Button>("forecast-cart");if(forecast!=null)side.Add(forecast);Text(sidebar,"Запасы остаются на следующие смены. Количество можно менять до подтверждения закупки.","notice");
            string[] order={"vegetables","greens","bun","meat","broth","cheese"};
            foreach(var row in rows.OrderBy(r=>Array.IndexOf(order,r.Q<IntegerField>().name.Substring(4))))
            {
                table.Add(row);row.AddToClassList("shopping-table-row");var field=row.Q<IntegerField>();string id=field.name.Substring(4);var line=state.Cart.First(x=>x.IngredientId==id);
                var name=row.Q<Label>("stock-"+id);var ingredient=new VisualElement();ingredient.AddToClassList("ingredient-cell");row.Insert(0,ingredient);ingredient.Add(Art("ingredient."+id,"ingredient-art-"+id,46,46));ingredient.Add(name);
                var price=Text(row,line.Price+" ◉","unit-price");row.Insert(1,price);
                var stepper=new VisualElement();stepper.AddToClassList("quantity-stepper");row.Add(stepper);stepper.Add(row.Q<Button>("minus-"+id));stepper.Add(field);stepper.Add(row.Q<Button>("plus-"+id));var sum=Text(row,"","line-total");sum.name="line-total-"+id;
            }
            LocalFooter(content);
        }

        private void ReferenceUpgrades(GameSnapshot state)
        {
            var panel=content.Q("campaign-content");panel?.AddToClassList("upgrades-reference");var grid=content.Q("campaign-cards");
            foreach(var flag in new[]{UpgradeFlags.None,UpgradeFlags.SharpKnife,UpgradeFlags.PowerfulBurner,UpgradeFlags.Assembly,UpgradeFlags.Training})
            {
                var radio=screen.Q<RadioButton>("upgrade-"+(int)flag);if(radio==null)continue;var card=radio.parent;
                while(card!=null&&!card.ClassListContains("game-card"))card=card.parent;if(card==null)continue;
                if(flag==UpgradeFlags.None){card.AddToClassList("skip-upgrade-card");radio.label="Без нового улучшения · 0";var parent=card.parent.parent;card.RemoveFromHierarchy();var checkout=parent.Q("campaign-detail");if(checkout!=null)parent.Insert(parent.IndexOf(checkout),card);else parent.Add(card);continue;}
                if((state.Campaign.OwnedUpgrades&flag)!=0){card.AddToClassList("bought");radio.label="Установлено";}
                var info=new VisualElement();info.AddToClassList("upgrade-info");foreach(var child in card.Children().ToArray())info.Add(child);card.Add(info);
                string key=flag==UpgradeFlags.SharpKnife?"knife":flag==UpgradeFlags.PowerfulBurner?"burner":flag==UpgradeFlags.Assembly?"assembly":"training";
                card.Insert(0,Art("upgrade."+key,"upgrade-art-"+(int)flag,120,120));card.AddToClassList("illustrated-upgrade");
            }
            if(grid!=null)ReferenceColumns(grid,2,20);if(panel!=null){var detail=panel.Q("campaign-detail");if(detail!=null)detail.AddToClassList("upgrade-checkout");LocalFooter(panel);}
        }
        private void ReferenceCampaign(GameSnapshot state)
        {
            string[] titles={"Первый вечер","Обеденный поток","Горячее меню","Мало места","Ограниченная поставка","Вечер открытия"};
            int number=0;foreach(var card in content.Query<VisualElement>(className:"game-card").ToList())
            {number++;card.AddToClassList("illustrated-campaign");var body=new VisualElement();body.AddToClassList("campaign-card-body");foreach(var child in card.Children().ToArray())body.Add(child);card.Add(body);card.Q<Label>("card-title").text="Смена "+number+" · "+titles[number-1];var preview=Art("home","campaign-art-"+number,260,150);preview.style.width=Length.Percent(100);preview.scaleMode=ScaleMode.ScaleAndCrop;card.Insert(0,preview);var badge=new Label(number.ToString());badge.AddToClassList("campaign-number");card.Add(badge);}
            var grid=content.Q("campaign-cards");ReferenceColumns(grid,3,20);LocalFooter(content);
            Responsive(grid,()=>{bool wide=screen.resolvedStyle.width>=1600;foreach(var image in grid.Query<Image>().ToList())image.style.height=wide?190:150;});
        }
        private void ReferenceResultHero(GameSnapshot state)
        {
            var hero=new VisualElement {name="result-hero"};hero.AddToClassList("result-hero");content.Insert(0,hero);Text(hero,"ИТОГИ СМЕНЫ","eyebrow");var result=state.Campaign?.CurrentResult;int stars=result?.Stars??state.Shift.Stars;
            var row=new VisualElement();row.AddToClassList("result-stars");hero.Add(row);for(int i=0;i<3;i++){var image=Art("icon.star","result-star-"+i,42,42);image.style.opacity=i<stars?1:.22f;row.Add(image);}
            var headline=Text(hero,state.Campaign?.IsComplete==true?"Кампания завершена!":(result?.GoalReached??state.Shift.GoalReached)?"Хорошая работа, шеф!":"Попробуем другой план","card-title");headline.name="result-headline";hero.Insert(1,headline);Text(hero,"Один вечер — новый опыт для вашей кухни.","result-summary");
            var columns=content.Children().Where(e=>e.ClassListContains("report-column")).ToArray();if(columns.Length<2)return;
            var finance=columns[0];var analysis=columns[1];finance.AddToClassList("finance-column");
            // Explicit vertical hero + non-wrapping column row avoids intrinsic
            // flex-wrap placing a report below the full-height hero line.
            var layout=new VisualElement {name="result-reference-layout"};layout.AddToClassList("result-reference-layout");content.Add(layout);layout.Add(hero);
            var columnRow=new VisualElement {name="result-columns"};columnRow.AddToClassList("result-columns");layout.Add(columnRow);columnRow.Add(finance);columnRow.Add(analysis);
            finance.Clear();analysis.Clear();Text(finance,"Деньги смены","card-title");
            int delivered=result?.Delivered??state.Shift.Delivered,lost=result?.Lost??state.Shift.Lost,missed=result?.Missed??state.Shift.Missed;
            void MoneyRow(string id,string key,string title,string value,bool total=false)
            {var line=new VisualElement {name="result-"+id};line.AddToClassList("finance-row");if(total)line.AddToClassList("finance-total");finance.Add(line);line.Add(Art("icon."+key,"finance-icon-"+id,21,21));var nameLabel=Text(line,title,"finance-name");nameLabel.name="finance-name";var valueLabel=Text(line,value,"finance-value");valueLabel.name="finance-value";}
            MoneyRow("delivered","bell","Выдано заказов",delivered+" / "+(state.Campaign?.Goal??state.Shift.Goal));MoneyRow("lost","close","Потеряно",lost.ToString());MoneyRow("missed","warning","Упущенный спрос",missed.ToString());
            MoneyRow("revenue","coin","Выручка","+"+(result?.Revenue??state.Shift.Revenue));MoneyRow("purchase","plate","Закупка","−"+(result?.PurchaseCost??state.Shift.PurchaseCost));MoneyRow("fixed","gear","Зарплата и расходы","−"+(result?.FixedCosts??state.Shift.FixedCosts));MoneyRow("fines","warning","Штрафы","−"+(result?.Fines??state.Shift.Fines));MoneyRow("money","coin","Остаток",(result?.Money??state.Shift.Money)+" ◉",true);
            Text(finance,"Расход сырья: "+(result?.ConsumedIngredientCost??state.Report?.ConsumedIngredientCost??0)+". Его стоимость уже учтена в закупке.","card-detail");
            Text(analysis,"Где терялось время","card-title");long station=result?.WaitingStationTicks??state.Report?.OrderDelays.Sum(x=>x.WaitingStationTicks)??0,chef=result?.WaitingChefTicks??state.Report?.OrderDelays.Sum(x=>x.WaitingChefTicks)??0,transport=result?.TransportTicks??state.Report?.OrderDelays.Sum(x=>x.TransportTicks)??0,work=result?.WorkingTicks??state.Report?.OrderDelays.Sum(x=>x.WorkingTicks)??0;long sum=station+chef+transport+work;
            foreach(var metric in new[]{("Ожидание станций",station),("Ожидание поваров",chef),("Переходы с продуктом",transport),("Работа над блюдами",work)})
            {Text(analysis,metric.Item1+" · "+metric.Item2/10f+" с","card-detail");var bar=new ProgressBar {lowValue=0,highValue=100,value=sum>0?100f*metric.Item2/sum:0};bar.AddToClassList("forecast-bar");analysis.Add(bar);}
            Text(analysis,"Суммарное время по заказам: один интервал учитывается только в одной причине. Упущенный спрос показан отдельно.","card-detail");
            var previous=state.Campaign?.PreviousAttempt;if(previous!=null)Text(analysis,$"Прошлая попытка: {previous.Delivered} выдано, остаток {previous.Money} ◉.","notice");else if(state.PreviousAttempt!=null)Text(analysis,$"Прошлая попытка: {state.PreviousAttempt.Delivered} выдано, остаток {state.PreviousAttempt.Money} ◉.","notice");
            Text(analysis,"Сравните очереди и переходы. Измените меню, команду или путь к рабочим станциям перед повтором.","notice");LocalFooter(layout);
        }
        private void UpdateReferencePresentation(GameSnapshot state)
        {
            if(state.Page==GamePage.MainMenu&&state.Campaign!=null&&state.Error==null&&(state.Campaign.SaveStatus==CampaignSaveStatus.Ready||state.Campaign.IsVolatile))feedback.text=(state.Campaign.IsVolatile?"Без сохранения: перезагрузка потеряет прогресс. ":"")+"После перезагрузки подготовка возвращает бюджет и склад до закупки; меню, команда, расстановка и корзина сохраняются.";
            var count=screen.Q<Label>("menu-selection-count");if(count!=null)count.text="Выбрано: "+state.DraftMenu.Count+" / 3";
            var forecastTotal=screen.Q<Label>("forecast-total");if(forecastTotal!=null)forecastTotal.text="Ожидается "+state.Shift.PotentialDemand+" заказов · цель "+(state.Campaign?.Goal??state.Shift.Goal);
            foreach(var recipe in state.Recipes){var mark=screen.Q("recipe-mark-"+recipe.Id);if(mark!=null)mark.style.display=state.DraftMenu.Contains(recipe.Id)?DisplayStyle.Flex:DisplayStyle.None;var price=screen.Q<Label>("recipe-price-"+recipe.Id);if(price!=null)price.text=recipe.Price+" ◉\nСырьё "+recipe.Cost+" ◉";}
            if(state.Page!=GamePage.Kitchen&&state.Page!=GamePage.Service)feedback.style.display=state.Error!=null||state.Campaign?.IsVolatile==true||state.Campaign?.SaveStatus==CampaignSaveStatus.WriteBlocked?DisplayStyle.Flex:DisplayStyle.None;
            if(inspectorArt!=null){var station=state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId);if(station!=null)inspectorArt.sprite=artwork.GetSprite("station."+station.Kind.ToString().ToLowerInvariant());}
            var list=screen.Q("forecast-list");if(list!=null)
            {
                list.Clear();foreach(var recipe in state.Recipes.Where(r=>state.DraftMenu.Contains(r.Id)))
                {var row=new VisualElement();row.AddToClassList("forecast-row");list.Add(row);Text(row,recipe.Name+" · "+Math.Max(0,recipe.ForecastCount),"card-detail");var bar=new ProgressBar {lowValue=0,highValue=100,value=state.Shift.PotentialDemand>0?100f*Math.Max(0,recipe.ForecastCount)/state.Shift.PotentialDemand:0};bar.AddToClassList("forecast-bar");row.Add(bar);}
                var notice=screen.Q<Label>("shared-stove-notice");if(notice!=null)notice.text=state.DraftMenu.Count==3?$"Общая плита: {state.ForecastStoveTicks/10f:0.#} с базовой работы. Блюда с горячим этапом делят одну станцию.":"Выберите ровно три блюда для прогноза.";
            }
            var total=screen.Q<Label>("shopping-total");if(total!=null)total.text=(state.CartPaid?"Оплачено: ":"К оплате: ")+state.CartCost+" ◉";
            var remaining=screen.Q<Label>("shopping-remaining");if(remaining!=null)remaining.text=(state.CartPaid?"Остаток после оплаты: ":"Останется после закупки: ")+(state.Shift.Money-(state.CartPaid?0:state.CartCost))+" ◉. Сохраните продукты на все три блюда.";
            foreach(var line in state.Cart){var label=screen.Q<Label>("line-total-"+line.IngredientId);if(label!=null)label.text=line.Quantity*line.Price+" ◉";}
            foreach(var page in new[]{GamePage.Menu,GamePage.Shopping,GamePage.Kitchen}){var button=screen.Q<Button>("step-"+page);if(button!=null){button.EnableInClassList("active",state.Page==page);button.SetEnabled(page==GamePage.Menu||state.DraftMenu.Count==3);}}
        }
        private sealed class PaperGrain:VisualElement
        {
            public PaperGrain(){pickingMode=PickingMode.Ignore;AddToClassList("paper-grain");generateVisualContent+=Draw;}
            private void Draw(MeshGenerationContext context)
            {var rect=contentRect;if(rect.width<=0||rect.height<=0)return;var painter=context.painter2D;painter.strokeColor=new Color(.42f,.27f,.15f,.035f);painter.lineWidth=1;for(float y=4;y<rect.height;y+=7){painter.BeginPath();painter.MoveTo(new Vector2(0,y));painter.LineTo(new Vector2(rect.width,Mathf.Min(rect.height,y+rect.width*.025f)));painter.Stroke();}}
        }
    }
}
