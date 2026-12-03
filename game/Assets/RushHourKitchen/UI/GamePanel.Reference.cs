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
            var image=new Image {name=name,sprite=artwork.GetSprite(key),scaleMode=ScaleMode.ScaleToFit,pickingMode=PickingMode.Ignore};image.AddToClassList("reference-art");image.style.width=width;image.style.height=height;return image;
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
            element.style.backgroundRepeat=new BackgroundRepeat(Repeat.NoRepeat,Repeat.NoRepeat);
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
                else if(name=="new-game"||name=="home-settings")IconButton(button,"plate");else if(name.Contains("campaign"))IconButton(button,"star");
            }
        }
        private void ApplyReferencePresentation(GameSnapshot state)
        {
            inspectorArt=null;content.Add(new PaperGrain());
            if(state.Page==GamePage.MainMenu)ReferenceHome(state);
            else if(state.Page==GamePage.Menu)ReferenceMenu(state);
            else if(state.Page==GamePage.Shopping)ReferenceShopping(state);
            else if(state.Page==GamePage.Kitchen)
            {
                inspectorArt=Art("station.fridge","station-preview",56,60);inspectorArt.AddToClassList("station-preview");var heading=new VisualElement();heading.AddToClassList("inspector-heading");var label=inspector.Q<Label>(className:"card-title");heading.Add(inspectorArt);if(label!=null)heading.Add(label);inspector.Insert(0,heading);
                foreach(var option in state.Crew)if(crewButtons.TryGetValue(option.Id,out var button))IconButton(button,option.Skills.StartsWith("Горячий",StringComparison.Ordinal)?"pot":option.Skills.StartsWith("Холодный",StringComparison.Ordinal)?"knife":"plate");
            }
            else if(state.Page==GamePage.Service)
            {screen.AddToClassList("service-screen");foreach(var id in state.DraftCrew)if(crewButtons.TryGetValue(id,out var button))IconButton(button,state.Crew.FirstOrDefault(c=>c.Id==id)?.Skills.StartsWith("Горячий",StringComparison.Ordinal)==true?"pot":"knife");}
            if(state.Page==GamePage.Menu||state.Page==GamePage.Shopping||state.Page==GamePage.Kitchen)ReferenceSteps(state);
            if(state.Page==GamePage.Upgrades)ReferenceUpgrades(state);
            if(state.Page==GamePage.Campaign)ReferenceCampaign();
            if(state.Page==GamePage.Results)ReferenceResultHero(state);
            if(state.Page==GamePage.Recovery)content.Insert(0,Art("icon.warning","recovery-symbol",48,48));
            IconBackground(hud,state.Page==GamePage.Service?"icon.clock":"icon.coin",22,8);hud.AddToClassList("illustrated-hud");
            ReferenceButtons();
        }
        private void ReferenceHome(GameSnapshot state)
        {
            var old=content.Q(className:"center-card");if(old==null)return;
            var buttons=old.Query<Button>().ToList();var description=old.Query<Label>(className:"card-detail").First();
            old.Clear();old.RemoveFromClassList("center-card");old.AddToClassList("home-layout");
            var copy=new VisualElement();copy.AddToClassList("home-copy");old.Add(copy);
            Text(copy,"ХОРОШИЙ ВЕЧЕР НАЧИНАЕТСЯ С ПЛАНА","eyebrow");copy.Add(Art("logo","home-logo",280,140));Text(copy,"Выберите меню, распределите работу и превратите маленькую кухню в слаженную команду.","home-intro");if(state.Campaign==null)copy.Add(description);
            var actions=new VisualElement();actions.AddToClassList("home-actions");copy.Add(actions);
            var continuation=buttons.FirstOrDefault(b=>b.name=="continue-game");if(continuation!=null)actions.Add(continuation);
            foreach(var button in buttons.Where(b=>b!=continuation))actions.Add(button);
            AddButton(actions,"home-settings","Настройки",OpenSettings);Text(copy,"ОДИНОЧНАЯ ИГРА · АКТИВНАЯ ПАУЗА","home-meta");
            var scene=new VisualElement();scene.AddToClassList("home-scene");old.Add(scene);var image=Art("home","home-diorama",600,480);image.style.width=Length.Percent(100);image.style.height=Length.Percent(100);scene.Add(image);
            var seal=new Label("ТВОЯ КУХНЯ\nТВОЙ ПЛАН СМЕНЫ");seal.AddToClassList("home-seal");scene.Add(seal);
        }
        private void ReferenceSteps(GameSnapshot state)
        {
            var tabs=new VisualElement {name="preparation-tabs"};tabs.AddToClassList("preparation-tabs");var header=screen.Q(className:"game-header");header.Insert(header.IndexOf(hud),tabs);
            var pages=new[]{GamePage.Menu,GamePage.Shopping,GamePage.Kitchen};var names=new[]{"Меню","Закупка","Кухня"};
            for(int i=0;i<pages.Length;i++){var page=pages[i];var button=AddButton(tabs,"step-"+page,(i+1)+"  "+names[i],()=>Send(new GameAction(GameActionKind.Navigate,page:page)));button.AddToClassList("step-tab");button.EnableInClassList("active",state.Page==page);}
        }
        private void ReferenceMenu(GameSnapshot state)
        {
            var frame=UiTemplates.Clone("ReferencePlanning","reference-planning");content.Add(frame);var grid=frame.Q("reference-grid");var side=frame.Q("reference-sidebar");
            Text(side,"Прогноз спроса","card-title");var list=new VisualElement {name="forecast-list"};side.Add(list);Text(side,"Три блюда определяют нагрузку всей кухни.","card-detail");var warning=Text(side,"","notice");warning.name="shared-stove-notice";
            foreach(var recipe in state.Recipes)
            {
                if(!recipeCards.TryGetValue(recipe.Id,out var card))continue;grid.Add(card);card.AddToClassList("recipe-card");var top=new VisualElement();top.AddToClassList("recipe-art-row");card.Insert(0,top);top.Add(Art("dish."+recipe.Id,"recipe-art-"+recipe.Id,64,64));
                var price=new Label(recipe.Price+" ◉");price.AddToClassList("recipe-price");top.Add(price);
                if(recipe.Operations.Count>0)
                {
                    var operations=new VisualElement {name="recipe-operations-"+recipe.Id};operations.AddToClassList("recipe-stats");card.Insert(card.IndexOf(card.Q("card-content")),operations);
                    foreach(var kind in new[]{StationKind.Prep,StationKind.Stove,StationKind.Assembly})
                    {var cell=new VisualElement();cell.AddToClassList("recipe-stat");operations.Add(cell);cell.Add(Art("icon."+(kind==StationKind.Prep?"knife":kind==StationKind.Stove?"pot":"plate"),"operation-icon",16,16));var operation=recipe.Operations.FirstOrDefault(o=>o.Station==kind);Text(cell,operation==null?"—":operation.BaseTicks/10f+"с","stat-value");}
                }
            }
        }
        private void ReferenceShopping(GameSnapshot state)
        {
            var rows=content.Children().Where(e=>e.ClassListContains("shopping-row")).ToArray();var frame=UiTemplates.Clone("ReferencePlanning","reference-planning");content.Add(frame);var table=frame.Q("reference-grid");table.AddToClassList("shopping-table");var side=frame.Q("reference-sidebar");
            Text(side,"Закупка на смену","card-title");var total=Text(side,"","shopping-total");total.name="shopping-total";Text(side,"Количество можно менять до подтверждения. Изменение оплаченной корзины возвращает только эту закупку.","card-detail");var remaining=Text(side,"","notice");remaining.name="shopping-remaining";
            var forecast=screen.Q<Button>("forecast-cart");var buy=screen.Q<Button>("buy-cart");if(forecast!=null)side.Add(forecast);if(buy!=null)side.Add(buy);
            foreach(var row in rows){table.Add(row);row.AddToClassList("shopping-table-row");var field=row.Q<IntegerField>();if(field==null)continue;string id=field.name.Substring(4);row.Insert(0,Art("ingredient."+id,"ingredient-art-"+id,44,44));var totalLabel=Text(row,"","line-total");totalLabel.name="line-total-"+id;}
        }
        private void ReferenceUpgrades(GameSnapshot state)
        {
            foreach(var flag in new[]{UpgradeFlags.None,UpgradeFlags.SharpKnife,UpgradeFlags.PowerfulBurner,UpgradeFlags.Assembly,UpgradeFlags.Training})
            {
                var radio=screen.Q<RadioButton>("upgrade-"+(int)flag);if(radio==null)continue;var card=radio.parent;
                while(card!=null&&!card.ClassListContains("game-card"))card=card.parent;if(card==null)continue;
                if(flag==UpgradeFlags.None){card.AddToClassList("skip-upgrade-card");radio.label="Без нового улучшения · 0";var parent=card.parent;card.RemoveFromHierarchy();parent.Add(card);continue;}
                if((state.Campaign.OwnedUpgrades&flag)!=0){card.AddToClassList("bought");radio.label="Установлено";}
                var info=new VisualElement();info.AddToClassList("upgrade-info");foreach(var child in card.Children().ToArray())info.Add(child);card.Add(info);
                string key=flag==UpgradeFlags.SharpKnife?"knife":flag==UpgradeFlags.PowerfulBurner?"burner":flag==UpgradeFlags.Assembly?"assembly":"training";
                card.Insert(0,Art("upgrade."+key,"upgrade-art-"+(int)flag,92,112));card.AddToClassList("illustrated-upgrade");
            }
        }
        private void ReferenceCampaign()
        {
            int number=0;foreach(var card in content.Query<VisualElement>(className:"game-card").ToList())
            {number++;card.AddToClassList("illustrated-campaign");var preview=Art("home","campaign-art-"+number,260,96);preview.style.width=Length.Percent(100);card.Insert(0,preview);var badge=new Label(number.ToString());badge.AddToClassList("campaign-number");card.Add(badge);}
        }
        private void ReferenceResultHero(GameSnapshot state)
        {
            var hero=new VisualElement {name="result-hero"};hero.AddToClassList("result-hero");content.Insert(0,hero);var result=state.Campaign?.CurrentResult;int stars=result?.Stars??state.Shift.Stars;
            var row=new VisualElement();row.AddToClassList("result-stars");hero.Add(row);for(int i=0;i<3;i++){var image=Art("icon.star","result-star-"+i,42,42);image.style.opacity=i<stars?1:.22f;row.Add(image);}
            var headline=Text(hero,state.Campaign?.IsComplete==true?"Кампания завершена!":(result?.GoalReached??state.Shift.GoalReached)?"Хорошая работа, шеф!":"Попробуем другой план","card-title");headline.name="result-headline";
            var columns=content.Children().Where(e=>e.ClassListContains("report-column")).ToArray();if(columns.Length<2)return;
            var finance=columns[0];var analysis=columns[1];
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
            Text(analysis,"Сравните очереди и переходы. Измените меню, команду или путь к рабочим станциям перед повтором.","notice");
        }
        private void UpdateReferencePresentation(GameSnapshot state)
        {
            if(state.Page==GamePage.MainMenu&&state.Campaign!=null&&state.Error==null&&(state.Campaign.SaveStatus==CampaignSaveStatus.Ready||state.Campaign.IsVolatile))feedback.text=(state.Campaign.IsVolatile?"Без сохранения: перезагрузка потеряет прогресс. ":"")+"После перезагрузки подготовка возвращает бюджет и склад до закупки; меню, команда, расстановка и корзина сохраняются.";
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
