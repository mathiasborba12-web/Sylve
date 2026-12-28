using UnityEngine;
namespace Sylve
{
    [CreateAssetMenu(menuName="Sylve/Matériaux et géométrie")]
    public sealed class RessourcesSylve : ScriptableObject
    {
        public GameObject modele,plateforme,cible;
        public Material sol,prairie,roche,ecorce,flore,feuilles,ivoire,sapin,laiton,orbe,halo,ombre,ciel,peau,couronne;
        public Mesh tache;
    }
}
