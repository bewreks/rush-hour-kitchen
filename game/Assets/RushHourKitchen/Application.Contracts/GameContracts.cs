using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Core;
using RHK.Kitchen.Contracts;

namespace RHK.Application.Contracts
{
    public enum GamePage { MainMenu, Menu, Shopping, Kitchen, Service, Results, Campaign, Upgrades, Recovery }
    public enum GameActionKind { Navigate, ToggleRecipe, ToggleChef, SetCartQuantity, BuyCart, ForecastCart, Start, TogglePriority, SetRecipeClosed, TogglePause, OpenSettings, CloseSettings, LoseFocus, Resume, SelectStation, PlaceStation, RotateStation, ResetLayout, SelectChef, SelectUpgrade, ConfirmAdvance, InitializeCampaign, NewCampaign, RetryCampaign, RestoreBackup, AcceptNoSave, DismissTutorial, SkipTutorial, RetrySave, BuyEquipment, DeployEquipment, StoreEquipment, DismissDecisionLesson, ContinueDecisionLesson,AssignOrder,ReturnOrder,ReorderOrder,ReplayCampaignShift,ReturnToCampaign }
    public sealed class GameAction
    {
        public GameActionKind Kind { get; }
        public string ChefId { get; }
        public string TargetId { get; }
        public int Value { get; }
        public bool Flag { get; }
        public GamePage Page { get; }
        public Cell Anchor { get; }
        public GameAction(GameActionKind kind,string targetId=null,int value=0,bool flag=false,GamePage page=GamePage.MainMenu,Cell anchor=default,string chefId=null)
        { ChefId=chefId;Kind=kind;TargetId=targetId;Value=value;Flag=flag;Page=page;Anchor=anchor; }
    }
    public sealed class RecipeOperationView
    {
        public StationKind Station {get;}
        public int BaseTicks {get;}
        public RecipeOperationView(StationKind station,int baseTicks){Station=station;BaseTicks=baseTicks;}
    }
    public sealed class RecipeOption
    {
        public string Id { get; }
        public string Name { get; }
        public int Price { get; }
        public int Cost { get; }
        public bool Unlocked { get; }
        public string Steps { get; }
        public IReadOnlyList<StationKind> Stations { get; }
        public int ForecastCount { get; }
        public IReadOnlyList<RecipeOperationView> Operations {get;}
        public RecipeOption(string id,string name,int price,int cost,bool unlocked,string steps,IEnumerable<StationKind> stations=null,int forecastCount=0,IEnumerable<RecipeOperationView> operations=null) {Operations=Array.AsReadOnly((operations??Array.Empty<RecipeOperationView>()).ToArray());Id=id;Name=name;Price=price;Cost=cost;Unlocked=unlocked;Steps=steps;Stations=Array.AsReadOnly((stations??Array.Empty<StationKind>()).ToArray());ForecastCount=forecastCount;}
    }
    public sealed class CrewOption
    {
        public string Id { get; }
        public string Name { get; }
        public string Skills { get; }
        public string ModelId { get; }
        public RHK.Staff.Contracts.ChefSkill Specialization {get;}
        public CrewOption(string id,string name,string skills,string modelId,RHK.Staff.Contracts.ChefSkill specialization=RHK.Staff.Contracts.ChefSkill.None) {Id=id;Name=name;Skills=skills;ModelId=modelId;Specialization=specialization;}
    }
    public sealed class CartLine
    {
        public string IngredientId { get; }
        public string Name { get; }
        public int Price { get; }
        public int Quantity { get; }
        public int Available { get; }
        public CartLine(string id,string name,int price,int quantity,int available) {IngredientId=id;Name=name;Price=price;Quantity=quantity;Available=available;}
    }
    public sealed class PlacementPreview
    {
        public StationPlacement Station { get; }
        public bool Allowed { get; }
        public string Reason { get; }
        public PlacementPreview(StationPlacement station,bool allowed,string reason=null) {Station=station;Allowed=allowed;Reason=reason;}
    }
    public sealed class GameSnapshot
    {
        public GamePage Page { get; }
        public ShiftSnapshot Shift { get; }
        public IReadOnlyList<RecipeOption> Recipes { get; }
        public IReadOnlyList<CrewOption> Crew { get; }
        public IReadOnlyList<CartLine> Cart { get; }
        public IReadOnlyList<string> DraftMenu { get; }
        public IReadOnlyList<string> DraftCrew { get; }
        public IReadOnlyList<PreparationIssue> Issues { get; }
        public KitchenLayout Layout { get; }
        public string SelectedStationId { get; }
        public string SelectedChefId { get; }
        public string Error { get; }
        public bool HasCampaign { get; }
        public GamePage ContinuePage { get; }
        public bool CanStart { get; }
        public bool CartPaid { get; }
        public ShiftSnapshot PreviousAttempt { get; }
        public ShiftReport Report { get; }
        public int ForecastStoveTicks { get; }
        public DemandOutlook DemandOutlook {get;}
        public DecisionForecast Decisions {get;}
        public CampaignSnapshot Campaign { get; }
        public EquipmentSnapshot Equipment {get;}
        public string KitchenConfigurationId {get;}
        public string KitchenConfigurationName {get;}
        public int CartCost=>Cart.Sum(i=>i.Price*i.Quantity);
        public GameSnapshot(GamePage page,ShiftSnapshot shift,KitchenLayout layout=null,IEnumerable<RecipeOption> recipes=null,IEnumerable<CrewOption> crew=null,IEnumerable<CartLine> cart=null,
            IEnumerable<string> draftMenu=null,IEnumerable<string> draftCrew=null,IEnumerable<PreparationIssue> issues=null,string selectedStationId=null,string selectedChefId=null,string error=null,
            bool hasCampaign=false,GamePage continuePage=GamePage.Menu,bool canStart=false,bool cartPaid=false,ShiftSnapshot previousAttempt=null,ShiftReport report=null,int forecastStoveTicks=0,CampaignSnapshot campaign=null,EquipmentSnapshot equipment=null,string kitchenConfigurationId="A",string kitchenConfigurationName=null,DemandOutlook demandOutlook=null,DecisionForecast decisions=null)
        {
            Decisions=decisions;DemandOutlook=demandOutlook;Page=page;Shift=shift;Layout=layout;Recipes=Array.AsReadOnly((recipes??Array.Empty<RecipeOption>()).ToArray());Crew=Array.AsReadOnly((crew??Array.Empty<CrewOption>()).ToArray());Cart=Array.AsReadOnly((cart??Array.Empty<CartLine>()).ToArray());
            DraftMenu=Array.AsReadOnly((draftMenu??Array.Empty<string>()).ToArray());DraftCrew=Array.AsReadOnly((draftCrew??Array.Empty<string>()).ToArray());Issues=Array.AsReadOnly((issues??Array.Empty<PreparationIssue>()).ToArray());SelectedStationId=selectedStationId;SelectedChefId=selectedChefId;Error=error;HasCampaign=hasCampaign;ContinuePage=continuePage;CanStart=canStart;CartPaid=cartPaid;PreviousAttempt=previousAttempt;Report=report;ForecastStoveTicks=forecastStoveTicks;Campaign=campaign;Equipment=equipment;KitchenConfigurationId=kitchenConfigurationId;KitchenConfigurationName=kitchenConfigurationName;
        }
    }
    public interface IPlayableSession : IDisposable
    {
        GameSnapshot Snapshot { get; }
        event Action<GameSnapshot> Changed;
        CommandResult Execute(GameAction action);
        int AdvanceElapsedMilliseconds(long milliseconds);
        PlacementPreview PreviewPlacement(string stationId,Cell anchor,int rotation);
        IPlayableSession CreateRetry();
    }
    /// <summary>A replacement factory that leaves the current owner alive until composition commits.</summary>
    public interface IRetryCandidateSource
    {
        IPlayableSession CreateRetryCandidate();
    }
    public interface IPlayfieldInteraction
    {
        bool TryGetCell(float screenX,float screenY,out Cell cell);
        // A picked tall model may project beyond the floor. Dragging still needs
        // that ray's floor projection; placement validation owns room bounds.
        bool TryProjectFloorCell(float screenX,float screenY,out Cell cell);
        string PickStation(float screenX,float screenY);
        // Selection outlives the cursor ghost: null ends the placement highlight.
        void SetPlacementTarget(string stationId,int rotation);
        void ShowPreview(PlacementPreview preview);
        void ClearPreview();
    }
    public interface IStationPlacementUi
    {
        string EquipmentToPlaceId { get; }
        void EndEquipmentPlacement();
        void ShowPlacementPreview(PlacementPreview preview);
    }
    public interface IPlayableInputGate : IInputGate
    {
        void FocusWorld();
        void SetDragState(bool dragging);
    }
}
