using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sylve
{
    [Serializable] public class Axe
    {
        public int axe;
        public float bas,haut,raideur,frein,limite,repos;
        public ArticulationDrive Moteur(float cible) => new ArticulationDrive
        {
            lowerLimit=bas, upperLimit=haut, stiffness=raideur,
            damping=frein, forceLimit=limite, target=cible,
            driveType=ArticulationDriveType.Force
        };
        public float Angle(float signal)
        {
            signal=Mathf.Clamp(signal,-1,1);
            // Plus de précision au voisinage du repos, sans interdire les fortes flexions.
            float gain=signal*(.56f+.44f*Mathf.Abs(signal));
            return repos+gain*(gain>0?haut-repos:repos-bas);
        }
    }

    [Serializable] public sealed class Segment
    {
        public string nom,parent;
        public Vector3 p,q,boite;
        public float masse,rayon;
        public Axe[] axes;
    }

    [Serializable] public class Anatomie
    {
        public Segment[] segments;
        static Anatomie chargee;
        public static Anatomie Lire()
        {
            if(chargee==null) chargee=JsonUtility.FromJson<Anatomie>(Resources.Load<TextAsset>("Anatomie").text);
            return chargee;
        }
    }

    public sealed class Membre
    {
        public Segment plan;
        public ArticulationBody corps;
        public Appui appui;
        public Collider volume;
        public int offset;
        // Dans l'espace réduit de PhysX, les axes pilotables se suivent avant
        // les axes verrouillés. À la cheville, Z est donc la composante 1.
        public int Indice(int j) => j;
        public Transform T => corps.transform;
        public Membre(Segment s,Transform parent,Vector3 position,Collider sol,int couche,int index,PhysicsMaterial mat)
        {
            plan=s; offset=index;
            var go=new GameObject(s.nom) {layer=couche};
            go.transform.SetParent(parent,false);
            go.transform.localPosition=position;
            corps=go.AddComponent<ArticulationBody>();
            corps.mass=s.masse;
            corps.useGravity=true;
            corps.linearDamping=.012f;
            corps.angularDamping=.045f;
            corps.maxAngularVelocity=24;
            corps.maxJointVelocity=17;
            corps.maxDepenetrationVelocity=2;
            corps.solverIterations=12;
            corps.solverVelocityIterations=4;
            corps.sleepThreshold=0;
            corps.jointFriction=.12f;
            if(!string.IsNullOrEmpty(s.parent))
            {
                corps.jointType=s.axes.Length==0? ArticulationJointType.FixedJoint :
                    s.axes.Length==1? ArticulationJointType.RevoluteJoint:ArticulationJointType.SphericalJoint;
                corps.matchAnchors=false;
                corps.anchorPosition=Vector3.zero;
                corps.parentAnchorPosition=position;
                corps.anchorRotation=Quaternion.identity;
                corps.parentAnchorRotation=Quaternion.identity;
                if(s.axes.Length>1)
                {
                    corps.swingYLock=ArticulationDofLock.LockedMotion;
                    corps.swingZLock=ArticulationDofLock.LockedMotion;
                }
                foreach(var a in s.axes)
                {
                    if(a.axe==0) corps.twistLock=ArticulationDofLock.LimitedMotion;
                    else if(a.axe==1) corps.swingYLock=ArticulationDofLock.LimitedMotion;
                    else corps.swingZLock=ArticulationDofLock.LimitedMotion;
                    Cible(a,0);
                }
            }
            if(s.rayon==0)
            {
                var box=go.AddComponent<BoxCollider>();
                box.center=s.q-s.p;
                box.size=s.boite;
                volume=box;
            }
            else
            {
                var v=s.q-s.p;
                var pivot=new GameObject("Volume") {layer=couche};
                pivot.transform.SetParent(T,false);
                pivot.transform.localPosition=v*.5f;
                pivot.transform.localRotation=Quaternion.FromToRotation(Vector3.up,v.normalized);
                var cap=pivot.AddComponent<CapsuleCollider>();
                cap.radius=s.rayon;
                cap.height=Mathf.Max(s.rayon*2,v.magnitude+s.rayon*.7f);
                volume=cap;
            }
            volume.sharedMaterial=mat;
            volume.contactOffset=.003f;
            appui=go.AddComponent<Appui>();
            appui.corps=corps;
            appui.sol=sol;
        }
        public void Cible(Axe a,float signal)
        {
            var drive=a.Moteur(a.Angle(signal));
            if(a.axe==0) corps.xDrive=drive;
            else if(a.axe==1) corps.yDrive=drive;
            else corps.zDrive=drive;
        }
    }

    public sealed class Corps
    {
        public const int Actions=30, Observations=48+Actions*3;
        public readonly Membre[] membres;
        public readonly Dictionary<string,Membre> os=new Dictionary<string,Membre>();
        public readonly Membre bassin,thorax,tete;
        public readonly Membre[] pieds;
        public readonly Foule[] foulees={new Foule(),new Foule()};
        public readonly float[] signaux=new float[Actions], vue=new float[Observations];
        readonly GameObject ensemble;
        public int pas,dernierPied=-1;
        public float cheminPieds, masse;
        public Vector3 Position => bassin.T.position;
        public Vector3 Tete => tete.T.TransformPoint((tete.plan.q-tete.plan.p)*.55f);
        public Quaternion Cap
        {
            get {
                var v=bassin.T.forward; v.y=0;
                return v.sqrMagnitude>.00001f?Quaternion.LookRotation(v):Quaternion.identity;
            }
        }
        public static PhysicsMaterial Materiau(string nom,float fixe,float glisse) => new PhysicsMaterial(nom)
        {
            staticFriction=fixe,dynamicFriction=glisse,bounciness=0,
            frictionCombine=PhysicsMaterialCombine.Average,bounceCombine=PhysicsMaterialCombine.Minimum
        };
        public Corps(Transform arene,Collider sol,int couche,PhysicsMaterial peau, PhysicsMaterial plante)
        {
            ensemble=new GameObject("Squelette physique");
            ensemble.transform.SetParent(arene,false);
            ensemble.SetActive(false);
            var plans=Anatomie.Lire().segments;
            membres=new Membre[plans.Length];
            int offset=0;
            for(int i=0;i<plans.Length;i++)
            {
                var s=plans[i];
                Membre parent=string.IsNullOrEmpty(s.parent) ? null : os[s.parent];
                var m=new Membre(s, parent==null ? ensemble.transform:parent.T,
                    parent==null ? s.p : s.p-parent.plan.p, sol,couche,offset,
                    s.nom.StartsWith("Pied")?plante:peau);
                os.Add(s.nom,m);
                membres[i]=m;
                offset+=s.axes.Length;
                masse+=s.masse;
            }
            if(offset!=Actions) throw new InvalidOperationException("Nombre de commandes incompatible.");
            bassin=os["Bassin"]; thorax=os["Thorax"]; tete=os["Tete"];
            pieds=new[]{os["PiedG"],os["PiedD"]};
            ensemble.SetActive(true);
            FiltrerContacts();
        }

        void FiltrerContacts()
        {
            // Les extrémités contiguës se recouvrent autour de leur pivot commun.
            foreach(var m in membres)
                if(!string.IsNullOrEmpty(m.plan.parent))
                    Physics.IgnoreCollision(m.volume,os[m.plan.parent].volume,true);
            Physics.IgnoreCollision(tete.volume,thorax.volume,true);
            foreach(string cote in new[]{"G","D"})
                Physics.IgnoreCollision(os["Cuisse"+cote].volume,os["Lombaires"].volume,true);
        }

        public void Replacer(Vector3 sol,Quaternion rotation)
        {
            // Seul le début de l'épisode fixe une pose. Le bassin reste ensuite libre
            // sur ses six degrés, sans ressort externe, couple correctif ou translation.
            // Reconstruire uniquement l'articulation concernée élimine aussi les
            // impulsions de contact mémorisées lors de la chute précédente.
            ensemble.SetActive(false);
            Array.Clear(signaux,0,signaux.Length);
            foreach(var m in membres)
            {
                m.T.SetPositionAndRotation(sol+rotation*m.plan.p,rotation);
                foreach(var a in m.plan.axes) m.Cible(a,0);
                m.appui.Effacer();
            }
            ensemble.SetActive(true);
            FiltrerContacts();
            bassin.corps.linearVelocity=Vector3.zero;
            bassin.corps.angularVelocity=Vector3.zero;
            bassin.corps.WakeUp();
            pas=0; dernierPied=-1; cheminPieds=0;
            for(int i=0;i<2;i++) foulees[i].Poser(sol+rotation*pieds[i].plan.p);
        }

        public void Desactiver() => ensemble.SetActive(false);
        public void Agir(float[] actions)
        {
            foreach(var m in membres)
            {
                for(int j=0;j<m.plan.axes.Length;j++)
                {
                    int i=m.offset+j;
                    float a=actions[i];
                    if(float.IsNaN(a)||float.IsInfinity(a)) throw new InvalidOperationException("Action non finie");
                    signaux[i]=Mathf.Lerp(signaux[i],Mathf.Clamp(a,-1,1),.54f);
                    m.Cible(m.plan.axes[j],signaux[i]);
                }
            }
        }
        public static float Distance(Vector3 a,Vector3 b)
        {
            float x=a.x-b.x,z=a.z-b.z;
            return Mathf.Sqrt(x*x+z*z);
        }

        public static float EcartCap(Vector3 avant,Vector3 direction) =>
            Regles.EcartCap(avant.x,avant.z,direction.x,direction.z);

        public Mesure Mesurer(Vector3 centre,Vector3 cible,bool marche=false,Vector3 depart=default)
        {
            var v=bassin.corps.linearVelocity;
            var m=new Mesure {distance=Distance(Position,cible),rayon=Distance(Position,centre),
                hautBassin=Position.y-centre.y, hautTete=Tete.y-centre.y,
                verticalite=thorax.T.up.y, vitesseChute=-v.y,vitessePlane=Mathf.Sqrt(v.x*v.x+v.z*v.z)};
            bool receptionDouble=!foulees[0].sol&&!foulees[1].sol&&pieds[0].appui.touche&&pieds[1].appui.touche;
            float volG=foulees[0].vol,volD=foulees[1].vol;
            for(int i=0;i<2;i++)
            {
                var pied=pieds[i]; var f=foulees[i];
                bool oppose=pieds[1-i].appui.touche;
                float avance=f.Lire(pied.appui.touche,pied.appui.glisse,pied.T.position,oppose,marche);
                if(marche)
                {
                    float versBalle=Distance(f.ancre,cible)-Distance(pied.T.position,cible);
                    if(avance>0)avance=versBalle>.03f ? Mathf.Min(avance,versBalle) : 0;
                    if(!f.sol && oppose && f.vol<.65f && dernierPied!=i)
                        m.amorce=Mathf.Max(m.amorce,versBalle*Mathf.Clamp01((pied.T.position.y-f.ancre.y)/.032f));
                }
                if(!receptionDouble && avance>0 && dernierPied!=i && m.verticalite>.76f && m.hautBassin>.67f)
                {
                    // Utiliser les deux durées précédentes pour que l'ordre de
                    // lecture gauche/droite ne favorise aucun pied.
                    if(oppose || (i==0?volD:volG)<.08f)
                    {
                        pas++; dernierPied=i; cheminPieds+=avance;
                    }
                }
                m.appui|=f.sol;
                m.glisse+=f.glisse;
            }
            m.pas=pas; m.cheminPieds=cheminPieds;
            Vector3 moyenne=Vector3.zero;
            foreach(var membre in membres)
            {
                if(marche)moyenne+=membre.corps.linearVelocity;
                if(membre!=pieds[0]&&membre!=pieds[1]) m.contactCorps|=membre.appui.touche;
                membre.appui.Effacer();
                if(membre.plan.axes.Length==0) continue;
                var forces=membre.corps.driveForce;
                for(int j=0;j<membre.plan.axes.Length;j++)
                {
                    float ratio=Mathf.Abs(forces[membre.Indice(j)])/membre.plan.axes[j].limite;
                    float excessif=Mathf.Clamp01((ratio-.55f)/.45f);
                    m.effort+=excessif*excessif/Actions;
                }
            }
            if(marche)
            {
                moyenne/=membres.Length;
                var direction=cible-Position;direction.y=0;direction.Normalize();
                m.vitesseAvant=Vector3.Dot(direction,moyenne);
                m.vitesseLaterale=Vector3.Dot(Vector3.Cross(Vector3.up,direction),moyenne);
                m.vitesseVerticale=moyenne.y;
                m.orientation=Vector3.Dot(direction,tete.T.forward);
                var avant=bassin.T.forward;
                m.angleCible=EcartCap(avant,cible-Position);
                m.angleOrigine=EcartCap(avant,cible-depart);
            }
            return m;
        }
        int index;
        void Note(float x) { vue[index++]=Mathf.Clamp(x,-5,5); }
        void Note(Vector3 v) {Note(v.x);Note(v.y);Note(v.z);}
        public float[] Observer(Vector3 centre,Vector3 cible,Regles regles)
        {
            index=0;
            var inv=Quaternion.Inverse(Cap);
            Note(inv*thorax.T.up); Note(inv*thorax.T.forward); Note(inv*bassin.T.up);
            Note(inv*bassin.corps.linearVelocity/3); Note(inv*bassin.corps.angularVelocity/7);
            Note(inv*thorax.corps.linearVelocity/3); Note(inv*thorax.corps.angularVelocity/7);
            Note(Position.y-centre.y); Note((Tete.y-centre.y)*.65f);
            var but=inv*(cible-Position); but.y=0;
            Note(but.normalized.x); Note(but.normalized.z); Note(but.magnitude/6);
            var bord=inv*(centre-Position);
            Note(bord.x/Regles.Rayon); Note(bord.z/Regles.Rayon);
            for(int i=0;i<2;i++)
            {
                Note(inv*(pieds[i].T.position-Position));
                Note(inv*pieds[i].corps.linearVelocity/4);
                Note(foulees[i].sol?1:0); Note(Mathf.Min(1,foulees[i].vol*2));
            }
            for(int i=0;i<3;i++) Note(i==regles.niveau ? 1:0);
            Note(regles.Temps/regles.Limite);
            foreach(var m in membres)
            {
                if(m.plan.axes.Length==0) continue;
                var q=m.corps.jointPosition;
                var u=m.corps.jointVelocity;
                for(int j=0;j<m.plan.axes.Length;j++)
                {
                    var a=m.plan.axes[j];
                    Note((q[m.Indice(j)]*Mathf.Rad2Deg-a.bas)*2f/(a.haut-a.bas)-1f);
                    Note(u[m.Indice(j)]/10);
                    Note(signaux[m.offset+j]);
                }
            }
            if(index!=Observations) throw new InvalidOperationException("Taille du vecteur d'observations");
            return vue;
        }
    }
}
