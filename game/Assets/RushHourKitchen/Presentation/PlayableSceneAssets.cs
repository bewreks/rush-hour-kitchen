using UnityEngine;

namespace RHK.Presentation
{
    public sealed class PlayableSceneAssets : ScriptableObject
    {
        public GameObject room,fridge,prep,stove,assembly,hatch,chefPrep,chefCook;
        public RuntimeAnimatorController prepAnimator,cookAnimator;
    }
}
