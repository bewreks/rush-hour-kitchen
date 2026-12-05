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
            if(button.name=="settings")button.style.backgroundPositionX=new BackgroundPosition(BackgroundPositionKeyword.Center);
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
        private void ReferenceButtons(VisualElement scope=null,Bindings owner=null)
        {
            scope=scope??screen;owner=owner??bindings;
            foreach(var button in scope.Query<Button>().ToList())
            {
                string name=button.name??"";
                if(button.ClassListContains("recipe-hit"))continue;
                if((button.ClassListContains("text-button")||name=="tutorial-skip")&&!button.ClassListContains("html-text-link"))
                {var link=new Controls.HtmlTextLinkSurface(button);owner.Own(link.Dispose);}
                if(name=="continue-game"||name=="start-shift"||name=="buy-cart"||name=="next-menu"||name=="confirm-advance"||name=="open-upgrades"||name=="restore-backup"||name=="tutorial-close")button.AddToClassList("primary");
                if(name=="settings"||name=="home-settings")IconButton(button,"gear");else if(name.Contains("retry")||name.Contains("replay")||name.Contains("reset"))IconButton(button,"reset");
                else if(name=="forecast-cart")IconButton(button,"bag");
                else if(name=="continue-game"||name=="start-shift")IconButton(button,"play");else if(name=="buy-cart"||name=="confirm-advance")IconButton(button,"coin");
                else if(name=="new-game")IconButton(button,"chef");else if(name.Contains("campaign"))IconButton(button,"chart");
                if(button.ClassListContains("primary"))button.style.unityBackgroundImageTintColor=new Color(1,.957f,.871f);
                if(name=="settings"&&scope.ClassListContains("page-service"))button.style.unityBackgroundImageTintColor=(Color)new Color32(248,231,198,255);
                // Only source .button controls use this surface. Cards/tabs/steppers
                // remain separate families, even though their runtime base is Button.
                bool special=button.ClassListContains("recipe-hit")||button.ClassListContains("step-tab")
                    ||button.ClassListContains("reference-crew-card")||button.ClassListContains("priority-button")
                    ||button.ClassListContains("text-button")||button.parent?.ClassListContains("quantity-stepper")==true
                    ||name.StartsWith("priority-",StringComparison.Ordinal)||name=="tutorial-skip"||name=="settings";
                bool sourceButton=!special;
                if(sourceButton && !button.ClassListContains("html-button-surface"))
                {
                    var sprite=button.style.backgroundImage.value.sprite;
                    bool homeAction=button.parent?.ClassListContains("home-actions")==true;
                    var paint=new Controls.HtmlButtonSurface(button,button.ClassListContains("primary"),sprite,homeAction?23:20,homeAction?20:9,homeAction?10:15);
                    owner.Own(paint.Dispose);
                }
            }
        }
        private void ApplyReferencePresentation(GameSnapshot state)
        {
            inspectorArt=null;serviceHud=null;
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
            else hud.style.unityBackgroundImageTintColor=(Color)new Color32(196,141,43,255);
            ReferenceButtons();
            ApplyPaperSurfaces(screen,bindings);
            if(state.Page==GamePage.Menu||state.Page==GamePage.Shopping)
            {var condition=screen.Q("shift-condition");var side=screen.Q(state.Page==GamePage.Menu?"menu-forecast":"shopping-forecast");if(condition!=null&&side!=null){side.Add(condition);condition.AddToClassList("source-condition");}}
            else if(state.Page!=GamePage.Kitchen&&state.Page!=GamePage.Service&&state.Page!=GamePage.Recovery)
            {var condition=screen.Q("shift-condition");if(condition!=null)condition.style.display=DisplayStyle.None;}

        }
        private void ReferenceHome(GameSnapshot state)
        {
            var old=content.Q(className:"center-card");if(old==null)return;
            var buttons=old.Query<Button>().ToList();old.Clear();old.RemoveFromClassList("center-card");old.AddToClassList("home-layout");
            var copy=new VisualElement();copy.AddToClassList("home-copy");old.Add(copy);
            Text(copy,"ХОРОШИЙ ВЕЧЕР НАЧИНАЕТСЯ С ПЛАНА","eyebrow");var logoWrap=new VisualElement();logoWrap.AddToClassList("home-logo-wrap");copy.Add(logoWrap);logoWrap.Add(Art("logo","home-logo",326,165));
            Text(copy,"<line-height=23.56px>Выберите меню, распределите работу и превратите маленькую кухню в слаженную команду.</line-height>","home-intro");
            var homeActions=new VisualElement();homeActions.AddToClassList("home-actions");copy.Add(homeActions);
            var continuation=buttons.FirstOrDefault(b=>b.name=="continue-game");if(continuation!=null)homeActions.Add(continuation);
            foreach(var button in buttons.Where(b=>b!=continuation)){if(button.name=="campaign-progress")button.text="Выбор смены";homeActions.Add(button);}
            AddButton(homeActions,"home-settings","Настройки",OpenSettings).style.marginBottom=0;var meta=Text(copy,"Одиночная игра · Активная пауза","home-meta");IconBackground(meta,"icon.leaf",15,0);meta.style.paddingLeft=22;
            var scene=new VisualElement();scene.AddToClassList("home-scene");old.Add(scene);var image=Art("home","home-diorama",600,480);image.style.width=Length.Percent(100);image.style.height=Length.Percent(100);scene.Add(image);
            LocalFooter(copy);Responsive(old,()=>{bool wide=screen.resolvedStyle.width>=1600;copy.style.width=wide?370:340;var logo=copy.Q<Image>("home-logo");logo.style.width=wide?356:326;logo.style.height=wide?180:165;});
        }
        private VisualElement ReferencePaper(VisualElement parent,string name)
        {var paper=new VisualElement{name=name};paper.AddToClassList("reference-paper");parent.Add(paper);return paper;}
        private static void ApplyPaperSurfaces(VisualElement scope,Bindings owned)
        {
            foreach(var target in scope.Query<VisualElement>().ToList())
            {
                bool paper=target.ClassListContains("reference-paper")||target.ClassListContains("settings-card")
                    ||target.ClassListContains("result-reference-layout")||target.ClassListContains("illustrated-upgrade")||target.name=="inspector-backdrop";
                if(!paper||target.ClassListContains("html-paper-bound")||(target.name=="inspector-backdrop"&&scope.ClassListContains("page-service")))continue;
                target.AddToClassList("html-paper-bound");var surface=new Controls.HtmlPaperSurface(target,target.ClassListContains("settings-card"),target.name=="menu-forecast"||target.name=="shopping-forecast");
                owned.Own(()=>{surface.Dispose();target.RemoveFromClassList("html-paper-bound");});
            }
        }
        private void Responsive(VisualElement target,Action apply)
        {EventCallback<GeometryChangedEvent> callback=evt=>apply();target.RegisterCallback(callback);bindings.Own(()=>target.UnregisterCallback(callback));target.schedule.Execute(apply);}
        private void ReferenceColumns(VisualElement grid,int columns,float gap)
        {Controls.ReferenceGrid.Arrange(grid,columns,gap);}
        private void LocalFooter(VisualElement parent)
        {var footer=new VisualElement();footer.AddToClassList("reference-footer");parent.Add(footer);footer.Add(feedback);footer.Add(actions);var old=screen.Q(className:"game-footer");if(old!=null)old.style.display=DisplayStyle.None;}

        private void ReferenceSteps(GameSnapshot state)
        {
            var tabs=new VisualElement {name="preparation-tabs"};tabs.AddToClassList("preparation-tabs");var header=screen.Q(className:"game-header");header.Insert(header.IndexOf(hud),tabs);
            var pages=new[]{GamePage.Menu,GamePage.Shopping,GamePage.Kitchen};var names=new[]{"Меню","Закупка","Кухня"};
            for(int i=0;i<pages.Length;i++){var page=pages[i];var button=Controls.PreparationStep.Create("step-"+page,i+1,names[i]);bindings.Click(button,()=>Send(new GameAction(GameActionKind.Navigate,page:page)));tabs.Add(button);button.EnableInClassList("active",state.Page==page);}
        }
        private void ReferenceMenu(GameSnapshot state)
        {
            var frame=new VisualElement();frame.AddToClassList("reference-planning");content.Add(frame);
            var paper=ReferencePaper(frame,"menu-paper");paper.AddToClassList("menu-paper");
            var heading=new VisualElement();heading.AddToClassList("section-heading");paper.Add(heading);Text(heading,"Что будем готовить?","card-title");var selected=Text(heading,"","selection-pill");selected.name="menu-selection-count";IconBackground(selected,"icon.check",16,10);selected.style.paddingLeft=31;
            var grid=new VisualElement();grid.AddToClassList("reference-grid");paper.Add(grid);
            var sidebar=new VisualElement();sidebar.AddToClassList("reference-side-column");frame.Add(sidebar);var side=ReferencePaper(sidebar,"menu-forecast");side.AddToClassList("reference-sidebar");
            Text(side,"Прогноз спроса","card-title");var list=new VisualElement{name="forecast-list"};side.Add(list);var forecastTotal=Text(side,"","card-detail");forecastTotal.name="forecast-total";forecastTotal.AddToClassList("forecast-total");var warning=Text(sidebar,"","notice");warning.name="shared-stove-notice";
            foreach(var recipe in state.Recipes)
            {
                if(!recipeCards.TryGetValue(recipe.Id,out var card))continue;grid.Add(card);card.AddToClassList("recipe-card");
                var surface=new Controls.HtmlRecipeCardSurface(card);bindings.Own(surface.Dispose);
                card.Q<Label>("card-detail").style.display=DisplayStyle.None;
                var button=card.Q<Button>();button.AddToClassList("recipe-hit");card.Add(button);
                EventCallback<FocusInEvent> enter=evt=>card.AddToClassList("has-focus");EventCallback<FocusOutEvent> leave=evt=>card.RemoveFromClassList("has-focus");button.RegisterCallback(enter);button.RegisterCallback(leave);bindings.Own(()=>{button.UnregisterCallback(enter);button.UnregisterCallback(leave);});
                var top=new VisualElement();top.AddToClassList("recipe-art-row");card.Insert(0,top);
                var dishArt=Art("dish."+recipe.Id,"recipe-art-"+recipe.Id,125,125);dishArt.style.width=StyleKeyword.Null;dishArt.style.height=StyleKeyword.Null;top.Add(dishArt);
                var economics=new Controls.RecipeEconomics(recipe.Id,artwork.GetSprite("icon.coin"));economics.SetAmounts(recipe.Price,recipe.Cost);top.Add(economics);
                var mark=new VisualElement{name="recipe-mark-"+recipe.Id,pickingMode=PickingMode.Ignore};mark.AddToClassList("selection-mark");card.Add(mark);
                var tick=Art("icon.check","recipe-check-"+recipe.Id,18,18);tick.tintColor=new Color32(255,248,226,255);mark.Add(tick);
                var operations=new VisualElement{name="recipe-operations-"+recipe.Id};operations.AddToClassList("recipe-stats");card.Insert(card.IndexOf(button),operations);
                foreach(var kind in new[]{StationKind.Prep,StationKind.Stove,StationKind.Assembly})
                {var cell=new VisualElement();cell.AddToClassList("recipe-stat");if(kind==StationKind.Assembly)cell.AddToClassList("last-stat");operations.Add(cell);cell.Add(Art("icon."+(kind==StationKind.Prep?"knife":kind==StationKind.Stove?"pot":"plate"),"operation-icon",14,14));var operation=recipe.Operations.FirstOrDefault(o=>o.Station==kind);Text(cell,operation==null?(kind==StationKind.Stove?"Без плиты":"—"):operation.BaseTicks/10f+" с","stat-value");}
                card.Q("card-content").style.display=DisplayStyle.None;
            }
            ReferenceColumns(grid,3,16);LocalFooter(paper);var summary=Text(actions,"Три блюда определяют нагрузку всей кухни.","menu-summary");actions.Insert(0,summary);
        }

        private void ReferenceShopping(GameSnapshot state)
        {
            var rows=content.Children().Where(e=>e.ClassListContains("shopping-row")).ToArray();var frame=new VisualElement();frame.AddToClassList("reference-planning");content.Add(frame);
            var table=ReferencePaper(frame,"shopping-table");table.AddToClassList("shopping-table");Text(table,"Укажите количество продуктов на предстоящую смену.","table-caption");
            var headings=new VisualElement();headings.AddToClassList("shopping-table-head");table.Add(headings);Text(headings,"Ингредиент","ingredient-heading");Text(headings,"Цена","unit-price");Text(headings,"Количество","quantity-heading");Text(headings,"Сумма","line-total");foreach(var label in headings.Children())label.AddToClassList("table-heading");
            var sidebar=new VisualElement();sidebar.AddToClassList("reference-side-column");frame.Add(sidebar);var side=ReferencePaper(sidebar,"shopping-forecast");side.AddToClassList("reference-sidebar");
            Text(side,"БЕЗ ЛИШНИХ ЗАПАСОВ","eyebrow");Text(side,"Закупка по прогнозу","card-title");Text(side,"Подберём ингредиенты для четырёх порций каждого выбранного блюда. Количества можно изменить.","shopping-hint");
            var forecast=screen.Q<Button>("forecast-cart");if(forecast!=null){forecast.text="Подобрать продукты";side.Add(forecast);}
            var totalRow=new VisualElement();totalRow.AddToClassList("shopping-money-row");totalRow.AddToClassList("shopping-money-total");side.Add(totalRow);var totalTitle=Text(totalRow,"К оплате","shopping-money-title");totalTitle.name="shopping-total-title";var total=Text(totalRow,"","shopping-total");total.name="shopping-total";
            var remainderRow=new VisualElement();remainderRow.AddToClassList("shopping-money-row");side.Add(remainderRow);Text(remainderRow,"Останется","shopping-money-title");var remaining=Text(remainderRow,"","shopping-balance");remaining.name="shopping-remaining";
            var notice=Text(sidebar,"Запасы переходят между сменами. Общие ингредиенты пригодятся для нескольких блюд.","notice");notice.name="shopping-carry-notice";notice.AddToClassList("shopping-carry-notice");
            string[] order={"vegetables","greens","bun","meat","broth","cheese"};
            foreach(var row in rows.OrderBy(r=>Array.IndexOf(order,r.Q<IntegerField>().name.Substring(4))))
            {
                table.Add(row);row.AddToClassList("shopping-table-row");var field=row.Q<IntegerField>();string id=field.name.Substring(4);var line=state.Cart.First(x=>x.IngredientId==id);
                var name=row.Q<Label>("stock-"+id);name.AddToClassList("ingredient-name");var ingredient=new VisualElement();ingredient.AddToClassList("ingredient-cell");row.Insert(0,ingredient);ingredient.Add(Art("ingredient."+id,"ingredient-art-"+id,46,46));var copy=new VisualElement();copy.AddToClassList("ingredient-copy");ingredient.Add(copy);copy.Add(name);var stock=Text(copy,"","ingredient-stock");stock.name="available-"+id;
                var price=Text(row,line.Price.ToString(),"unit-price");row.Insert(1,price);
                var quantityCell=new VisualElement();quantityCell.AddToClassList("quantity-cell");row.Add(quantityCell);var stepper=new VisualElement();stepper.AddToClassList("quantity-stepper");quantityCell.Add(stepper);stepper.Add(row.Q<Button>("minus-"+id));stepper.Add(field);stepper.Add(row.Q<Button>("plus-"+id));var sum=Text(row,"","line-total");sum.name="line-total-"+id;
            }
            LocalFooter(content);actions.AddToClassList("source-foot-actions");var back=screen.Q<Button>("to-menu");back.text="К меню";back.AddToClassList("footer-back");actions.Insert(0,back);screen.Q<Button>("to-kitchen").style.display=DisplayStyle.None;
        }

        private void ReferenceUpgrades(GameSnapshot state)
        {
            var panel=content.Q("campaign-content");panel?.AddToClassList("upgrades-reference");var grid=content.Q("campaign-cards");
            foreach(var flag in new[]{UpgradeFlags.None,UpgradeFlags.SharpKnife,UpgradeFlags.PowerfulBurner,UpgradeFlags.Assembly,UpgradeFlags.Training})
            {
                var radio=screen.Q<RadioButton>("upgrade-"+(int)flag);if(radio==null)continue;var card=radio.parent;
                while(card!=null&&!card.ClassListContains("game-card"))card=card.parent;if(card==null)continue;
                var choice=new Controls.HtmlRadioSurface(radio,card);bindings.Own(choice.Dispose);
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
            var summary=content.Q("campaign-summary");if(summary!=null)summary.style.display=state.Campaign?.IsComplete==true?DisplayStyle.Flex:DisplayStyle.None;
            string[] titles={"Первый вечер","Обеденный поток","Горячее меню","Мало места","Холодный вечер","Вечер открытия"};
            string[] descriptions={"Познакомьтесь со своей кухней","Справьтесь с первым наплывом","Найдите баланс нагрузки на плиту","Перестройте тесную кухню","Соберите холодные линии к двум выдачам","Проведите идеальный вечер"};
            int number=0;foreach(var card in content.Query<VisualElement>(className:"game-card").ToList())
            {
                number++;card.AddToClassList("illustrated-campaign");
                var result=state.Campaign?.Results.FirstOrDefault(x=>x.ShiftNumber==number)??(state.Campaign?.CurrentResult?.ShiftNumber==number?state.Campaign.CurrentResult:null);
                bool locked=number>(state.Campaign?.ShiftNumber??1),active=!locked&&(result==null||!result.GoalReached);
                card.EnableInClassList("campaign-locked",locked);card.EnableInClassList("campaign-current",active);var cardSurface=new Controls.HtmlRecipeCardSurface(card,true);bindings.Own(cardSurface.Dispose);
                var body=new VisualElement();body.AddToClassList("campaign-card-body");
                foreach(var child in card.Children().ToArray())body.Add(child);card.Add(body);
                card.Q<Label>("card-title").text=titles[number-1];
                var description=Text(body,descriptions[number-1],"campaign-description");body.Insert(1,description);
                var detail=card.Q<Label>("card-detail");
                if(locked)detail.text="После предыдущей смены";else if(result?.GoalReached==true)detail.text="Завершено";
                if(active)
                {
                    detail.text="Продолжить";
                    var resume=new Button {name="campaign-continue-"+number,tooltip="Продолжить текущую смену"};resume.AddToClassList("recipe-hit");resume.AddToClassList("campaign-hit");
                    bindings.Click(resume,()=>Send(new GameAction(GameActionKind.Navigate,page:current.Campaign?.CurrentResult!=null?GamePage.Results:current.ContinuePage)));card.Add(resume);
                }
                var statusRow=new VisualElement();statusRow.AddToClassList("campaign-status-row");body.Insert(body.IndexOf(detail),statusRow);statusRow.Add(detail);
                var definition=state.Campaign?.Shifts.FirstOrDefault(d=>d.Number==number);
                if(definition!=null)Text(statusRow,definition.DemandCount+" заказов","campaign-count");
                detail.AddToClassList("campaign-status");
                if(result?.GoalReached==true)
                {
                    var stars=new VisualElement();stars.AddToClassList("campaign-stars");statusRow.Insert(0,stars);
                    for(int i=0;i<3;i++){var star=Art("icon.star","campaign-star-"+number+"-"+i,13,13);star.tintColor=new Color32(184,121,57,255);star.style.opacity=i<result.Stars?1:.3f;stars.Add(star);}
                    detail.style.paddingLeft=0;
                }
                else {IconBackground(detail,locked?"icon.lock":"icon.play",14,0);detail.style.paddingLeft=21;}
                var previewKey=string.IsNullOrEmpty(definition?.KitchenConfigurationId)?(number==1?"campaign.first":number==2?"home":"campaign.layout"):"room."+definition.KitchenConfigurationId;
                var preview=Art(previewKey,"campaign-art-"+number,260,150);
                if(!string.IsNullOrEmpty(definition?.KitchenConfigurationName))preview.tooltip=definition.KitchenConfigurationName;
                preview.AddToClassList("campaign-preview");preview.style.height=StyleKeyword.Null;preview.style.width=Length.Percent(100);preview.scaleMode=ScaleMode.ScaleAndCrop;card.Insert(0,preview);
                var badge=new Label(number.ToString());badge.AddToClassList("campaign-number");card.Add(badge);
            }
            var grid=content.Q("campaign-cards");ReferenceColumns(grid,3,20);LocalFooter(content);
            screen.EnableInClassList("campaign-volatile",state.Campaign?.IsVolatile==true);screen.EnableInClassList("campaign-complete",state.Campaign?.IsComplete==true);
        }
        private void ReferenceResultHero(GameSnapshot state)
        {
            var hero=new VisualElement {name="result-hero"};hero.AddToClassList("result-hero");content.Insert(0,hero);Text(hero,"СМЕНА "+(state.Campaign?.CurrentResult?.ShiftNumber??1),"eyebrow");var result=state.Campaign?.CurrentResult;int stars=result?.Stars??state.Shift.Stars;
            var row=new VisualElement();row.AddToClassList("result-stars");hero.Add(row);for(int i=0;i<3;i++){var image=Art("icon.star","result-star-"+i,42,42);image.tintColor=new Color32(196,141,43,255);image.style.opacity=i<stars?1:.22f;row.Add(image);}
            var headline=Text(hero,state.Campaign?.IsComplete==true?"Кампания завершена!":(result?.GoalReached??state.Shift.GoalReached)?"Хорошая работа, шеф!":"Попробуем другой план","card-title");headline.name="result-headline";hero.Insert(1,headline);Text(hero,"Выдано "+(result?.Delivered??state.Shift.Delivered)+" заказов · цель "+(state.Campaign?.Goal??state.Shift.Goal),"result-summary");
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
            MoneyRow("delivered","bell","Выдано заказов",delivered+" / "+(state.Campaign?.Goal??state.Shift.Goal));MoneyRow("lost","close","Не выдано в срок",lost.ToString());MoneyRow("missed","warning","Не принято заявок",missed.ToString());
            MoneyRow("revenue","coin","Выручка за блюда","+"+(result?.Revenue??state.Shift.Revenue));MoneyRow("purchase","plate","Закупка продуктов","−"+(result?.PurchaseCost??state.Shift.PurchaseCost));MoneyRow("fixed","gear","Зарплата и расходы","−"+(result?.FixedCosts??state.Shift.FixedCosts));MoneyRow("fines","warning","Штрафы за потери","−"+(result?.Fines??state.Shift.Fines));MoneyRow("money","coin","Деньги после смены",(result?.Money??state.Shift.Money)+" ◉",true);
            Text(finance,"Потери — принятые заказы без выдачи. Не принято — отказ в новой заявке.\nРасход сырья: "+(result?.ConsumedIngredientCost??state.Report?.ConsumedIngredientCost??0)+" — уже входит в закупку.","card-detail");
            Text(analysis,"Где терялось время","card-title");long station=result?.WaitingStationTicks??state.Report?.OrderDelays.Sum(x=>x.WaitingStationTicks)??0,chef=result?.WaitingChefTicks??state.Report?.OrderDelays.Sum(x=>x.WaitingChefTicks)??0,transport=result?.TransportTicks??state.Report?.OrderDelays.Sum(x=>x.TransportTicks)??0,work=result?.WorkingTicks??state.Report?.OrderDelays.Sum(x=>x.WorkingTicks)??0;long sum=station+chef+transport+work;
            foreach(var metric in new[]{("Ждали занятую станцию",station),("Ждали свободного повара",chef),("Ходьба и перенос продуктов",transport),("Операции у станций",work)})
            {Text(analysis,metric.Item1+" · "+metric.Item2/10f+" с","card-detail");var bar=new ProgressBar {lowValue=0,highValue=100,value=sum>0?100f*metric.Item2/sum:0};bar.AddToClassList("forecast-bar");analysis.Add(bar);}
            Text(analysis,"Сумма по принятым заказам может быть больше длительности смены. Внутри заказа двойного учёта нет.","card-detail");
            var previous=state.Campaign?.PreviousAttempt;if(previous!=null)Text(analysis,$"Прошлая попытка: {previous.Delivered} выдано, остаток {previous.Money} ◉.","notice");else if(state.PreviousAttempt!=null)Text(analysis,$"Прошлая попытка: {state.PreviousAttempt.Delivered} выдано, остаток {state.PreviousAttempt.Money} ◉.","notice");
            Text(analysis,"Сравните очереди и переходы. Измените меню, команду или путь к рабочим станциям перед повтором.","notice");LocalFooter(layout);var retry=actions.Q<Button>("retry-shift");if(retry!=null)retry.AddToClassList("footer-back");
        }
        private void UpdateReferencePresentation(GameSnapshot state)
        {
            var continuation=screen.Q<Button>("continue-game");if(continuation!=null){continuation.SetEnabled(state.HasCampaign);continuation.style.display=state.HasCampaign?DisplayStyle.Flex:DisplayStyle.None;}
            var phase=screen.Q<Label>("eyebrow");if(phase!=null){if(state.Page==GamePage.Campaign)phase.text="КАМПАНИЯ · ШЕСТЬ СМЕН";else if(state.Page==GamePage.Upgrades)phase.text="ПЕРЕД СЛЕДУЮЩЕЙ СМЕНОЙ";else if(state.Page==GamePage.Results)phase.text="ВЕЧЕР ЗАКОНЧЕН";else if(state.Page==GamePage.Menu||state.Page==GamePage.Shopping||state.Page==GamePage.Kitchen)phase.text="СМЕНА "+(state.Campaign?.ShiftNumber??1)+" · ПОДГОТОВКА";}
            if(state.Page==GamePage.MainMenu&&state.Campaign!=null&&state.Error==null&&(state.Campaign.SaveStatus==CampaignSaveStatus.Ready||state.Campaign.IsVolatile))feedback.text=(state.Campaign.IsVolatile?"Без сохранения: перезагрузка потеряет прогресс. ":"")+"После перезагрузки подготовка возвращает бюджет и склад до закупки; меню, команда, расстановка и корзина сохраняются.";
            var count=screen.Q<Label>("menu-selection-count");if(count!=null){count.text="Выбрано "+state.DraftMenu.Count+" из 3";count.EnableInClassList("positive",state.DraftMenu.Count==3);}
            var forecastTotal=screen.Q<Label>("forecast-total");if(forecastTotal!=null)forecastTotal.text="Ожидается "+state.Shift.PotentialDemand+" заказов · цель "+(state.Campaign?.Goal??state.Shift.Goal);
            foreach(var recipe in state.Recipes){var tick=screen.Q("recipe-check-"+recipe.Id);if(tick!=null)tick.style.display=state.DraftMenu.Contains(recipe.Id)?DisplayStyle.Flex:DisplayStyle.None;screen.Q<Controls.RecipeEconomics>("recipe-economics-"+recipe.Id)?.SetAmounts(recipe.Price,recipe.Cost);}
            if(state.Page!=GamePage.Kitchen&&state.Page!=GamePage.Service)feedback.style.display=state.Error!=null||state.Campaign?.IsVolatile==true||state.Campaign?.SaveStatus==CampaignSaveStatus.WriteBlocked?DisplayStyle.Flex:DisplayStyle.None;
            if(inspectorArt!=null){var station=state.Shift.Stations.FirstOrDefault(s=>s.Id==state.SelectedStationId);if(station!=null)inspectorArt.sprite=artwork.GetSprite("station."+station.Kind.ToString().ToLowerInvariant()+"."+station.Rotation);}
            var list=screen.Q("forecast-list");if(list!=null)
            {
                list.Clear();foreach(var recipe in state.Recipes.Where(r=>state.DraftMenu.Contains(r.Id)))
                {var row=new VisualElement();row.AddToClassList("forecast-row");list.Add(row);Text(row,recipe.Name+" · "+Math.Max(0,recipe.ForecastCount),"card-detail");var bar=new ProgressBar {lowValue=0,highValue=100,value=state.Shift.PotentialDemand>0?100f*Math.Max(0,recipe.ForecastCount)/state.Shift.PotentialDemand:0};bar.AddToClassList("forecast-bar");row.Add(bar);}
                var notice=screen.Q<Label>("shared-stove-notice");if(notice!=null)notice.text=state.DraftMenu.Count==3?$"Горячие операции: {state.ForecastStoveTicks/10f:0.#} с базовой работы.":"Выберите ровно три блюда для прогноза.";
            }
            var total=screen.Q<Label>("shopping-total");if(total!=null)total.text=state.CartCost.ToString();var totalTitle=screen.Q<Label>("shopping-total-title");if(totalTitle!=null)totalTitle.text=state.CartPaid?"Оплачено":"К оплате";
            var remaining=screen.Q<Label>("shopping-remaining");if(remaining!=null)remaining.text=(state.Shift.Money-(state.CartPaid?0:state.CartCost)).ToString();
            var carry=screen.Q<Label>("shopping-carry-notice");if(carry!=null){bool enough=state.CartPaid||state.CartCost<=state.Shift.Money;carry.EnableInClassList("success",enough);carry.text=enough?"Запасы переходят между сменами. Общие ингредиенты пригодятся для нескольких блюд.":"Недостаточно денег. Уменьшите количество продуктов или измените меню.";}
            foreach(var line in state.Cart){var label=screen.Q<Label>("line-total-"+line.IngredientId);if(label!=null)label.text=(line.Quantity*line.Price).ToString();if(state.Page==GamePage.Shopping){var name=screen.Q<Label>("stock-"+line.IngredientId);if(name!=null)name.text=line.Name;var stock=screen.Q<Label>("available-"+line.IngredientId);if(stock!=null)stock.text="На складе: "+line.Available;}}
            foreach(var page in new[]{GamePage.Menu,GamePage.Shopping,GamePage.Kitchen}){var button=screen.Q<Button>("step-"+page);if(button!=null){button.EnableInClassList("active",state.Page==page);button.SetEnabled(page==GamePage.Menu||state.DraftMenu.Count==3);}}
        }
    }
}
