using System;
using System.Collections.Generic;
using System.Linq;
using RHK.Kitchen.Contracts;
namespace RHK.Application.Contracts
{
    public sealed class EquipmentOffer
    {
        public StationKind Kind {get;} public string Name {get;} public int Price {get;} public bool CanBuy {get;} public string Reason {get;}
        public EquipmentOffer(StationKind kind,string name,int price,bool canBuy,string reason=null){Kind=kind;Name=name;Price=price;CanBuy=canBuy;Reason=reason;}
    }
    public sealed class EquipmentItem
    {
        public string Id {get;} public StationKind Kind {get;} public string Name {get;} public bool IsDeployed {get;} public bool CanDeploy {get;} public bool CanStore {get;}
        public EquipmentItem(string id,StationKind kind,string name,bool deployed,bool canDeploy,bool canStore){Id=id;Kind=kind;Name=name;IsDeployed=deployed;CanDeploy=canDeploy;CanStore=canStore;}
    }
    public sealed class EquipmentSnapshot
    {
        public IReadOnlyList<EquipmentOffer> Catalog {get;} public IReadOnlyList<EquipmentItem> Owned {get;} public int MinimumReserve {get;} public bool CanPurchase {get;} public string Message {get;}
        public EquipmentSnapshot(IEnumerable<EquipmentOffer> catalog,IEnumerable<EquipmentItem> owned,int minimumReserve,bool canPurchase,string message=null)
        {Catalog=Array.AsReadOnly(catalog.ToArray());Owned=Array.AsReadOnly(owned.ToArray());MinimumReserve=minimumReserve;CanPurchase=canPurchase;Message=message;}
    }
}
