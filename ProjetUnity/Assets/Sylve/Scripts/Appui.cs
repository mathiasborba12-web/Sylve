using UnityEngine;

namespace Sylve
{
    // Seuls les contacts avec le sol de CETTE arène comptent. Les collisions
    // entre segments du corps n'annoncent ni un appui ni une chute.
    public sealed class Appui : MonoBehaviour
    {
        public Collider sol;
        public ArticulationBody corps;
        public bool touche { get; private set; }
        public float glisse { get; private set; }
        public Vector3 point { get; private set; }
        int nb;
        float cumul;
        public void Effacer()
        {
            touche=false; glisse=0; nb=0; cumul=0; point=Vector3.zero;
        }
        void OnCollisionEnter(Collision c) => Relever(c);
        void OnCollisionStay(Collision c) => Relever(c);
        void Relever(Collision c)
        {
            if(c.collider!=sol) return;
            for(int i=0;i<c.contactCount;i++)
            {
                var contact=c.GetContact(i);
                if(contact.normal.y<0.45f || contact.separation>0.009f) continue;
                touche=true;
                var p=contact.point;
                var v=corps.GetPointVelocity(p);
                cumul+=Mathf.Sqrt(v.x*v.x+v.z*v.z);
                point=(point*nb+p)/(nb+1);
                nb++;
                glisse=cumul/nb;
            }
        }
    }

    public sealed class Foule
    {
        public bool sol;
        public float vol, glisse, levee, depuis;
        public Vector3 ancre;
        public bool arme;
        int appuiOppose, volCommun;
        bool saut;

        public void Poser(Vector3 p)
        {
            sol=true; ancre=p; vol=glisse=levee=depuis=0; arme=saut=false;
            appuiOppose=volCommun=0;
        }

        // Un appui ne devient un pas que si le pied a été soulevé, déplacé
        // et reposé sans forte vitesse tangentielle. La phase de vol est libre.
        public float Lire(bool ici, float vitesse, Vector3 p, bool autreAuSol, bool marche=false)
        {
            glisse=ici ? vitesse : 0;
            depuis+=Regles.Dt;
            float resultat=0;
            if(!ici)
            {
                if(sol) { ancre=p; vol=0; levee=0; appuiOppose=volCommun=0; saut=false; }
                vol+=Regles.Dt;
                if(autreAuSol) { appuiOppose++; volCommun=0; }
                else if(++volCommun>=9) saut=true;
                levee=Mathf.Max(levee,p.y-ancre.y);
                // Un vrai transfert de charge exige au moins 40 ms sur l'autre
                // pied. Les deux pieds en l'air pendant 90 ms invalident ce cycle.
                arme=!saut && appuiOppose>=4 && vol>=(marche?.049f:.066f) && levee>(marche?.012f:.022f);
            }
            else
            {
                if(!sol && arme && depuis>0.125f && glisse<0.85f)
                {
                    Vector3 delta=p-ancre;
                    delta.y=0;
                    if(delta.magnitude>(marche?.045f:.085f)) {resultat=Mathf.Min(.82f,delta.magnitude);depuis=0;}
                }
                vol=0; arme=false;
            }
            sol=ici;
            return resultat;
        }
    }
}
