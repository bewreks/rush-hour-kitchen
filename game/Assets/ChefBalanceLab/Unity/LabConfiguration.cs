using System;
using UnityEngine;
namespace RHK.BalanceLab.Unity
{
    public sealed class LabConfiguration:MonoBehaviour
    {
        [SerializeField] private TextAsset profiles;
        public TextAsset Profiles {get=>profiles;set=>profiles=value;}
        public BalanceRegistry Read()=>profiles==null?throw new InvalidOperationException("Не задан JSON четырёх балансировок стенда."):BalanceRegistry.Parse(profiles.text);
    }
}
