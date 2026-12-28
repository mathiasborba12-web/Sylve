using System;
using System.IO;
using System.Text;

namespace Sylve
{
    // Évaluation locale du même acteur qu'en Python. Aucun optimiseur n'est chargé
    // en mode observation. Chaque arène dispose de son propre générateur aléatoire.
    public sealed class Politique
    {
        sealed class Couche
        {
            readonly int entrees, sorties;
            readonly float[] matrice, biais;
            public Couche(BinaryReader r,int n,int m)
            {
                entrees=n;sorties=m;
                matrice=Lire(r,n*m);biais=Lire(r,m);
            }
            public void Appliquer(float[] x,float[] y,bool tanh)
            {
                int k=0;
                for(int i=0;i<sorties;i++)
                {
                    float v=biais[i];
                    for(int j=0;j<entrees;j++) v+=matrice[k++]*x[j];
                    y[i]=tanh?(float)Math.Tanh(v):v;
                }
            }
        }
        public const int Entrees=138, Sorties=30;
        readonly Couche a,b,c;
        readonly float[] sigma;
        // Les matrices sont lues en commun. Chaque fil d'observation conserve
        // ses deux couches intermédiaires et ne touche pas à celles des autres.
        [ThreadStatic] static float[] un;
        [ThreadStatic] static float[] deux;
        static float[] Lire(BinaryReader r,int nb)
        {
            var v=new float[nb];
            for(int i=0;i<nb;i++)
            {
                v[i]=r.ReadSingle();
                if(float.IsNaN(v[i])||float.IsInfinity(v[i]))throw new InvalidDataException("Valeur de réseau non finie.");
            }
            return v;
        }
        public Politique(byte[] octets)
        {
            using(var flux=new MemoryStream(octets,false))
            using(var r=new BinaryReader(flux))
            {
                if(Encoding.ASCII.GetString(r.ReadBytes(8))!="SYLVE001")throw new InvalidDataException("Fichier Sylve non reconnu.");
                int i=r.ReadInt32(),n=r.ReadInt32(),m=r.ReadInt32(),o=r.ReadInt32();
                if(i!=Entrees||o!=Sorties||n!=192||m!=128)throw new InvalidDataException("Dimensions incompatibles.");
                a=new Couche(r,i,n);b=new Couche(r,n,m);c=new Couche(r,m,o);
                sigma=Lire(r,o);
                for(int j=0;j<o;j++)sigma[j]=(float)Math.Exp(sigma[j]);
                if(flux.Position!=flux.Length)throw new InvalidDataException("Taille de la sauvegarde incorrecte.");
            }
        }
        public void Evaluer(float[] obs,float[] actions,float exploration,Random hasard)
        {
            if(obs.Length!=Entrees||actions.Length!=Sorties)throw new ArgumentException("Taille de vecteur incompatible.");
            if(un==null){un=new float[192];deux=new float[128];}
            a.Appliquer(obs,un,true);b.Appliquer(un,deux,true);c.Appliquer(deux,actions,false);
            if(exploration>0)
            {
                for(int j=0;j<Sorties;j+=2)
                {
                    double r=Math.Sqrt(-2d*Math.Log(1d-hasard.NextDouble()))*exploration;
                    double angle=hasard.NextDouble()*2*Math.PI;
                    actions[j]+=sigma[j]*(float)(r*Math.Cos(angle));
                    actions[j+1]+=sigma[j+1]*(float)(r*Math.Sin(angle));
                }
            }
            for(int j=0;j<Sorties;j++)actions[j]=(float)Math.Tanh(actions[j]);
        }
    }
}
