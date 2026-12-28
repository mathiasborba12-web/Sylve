using UnityEngine;
using Unity.MLAgents;
using Unity.MLAgents.Actuators;
using Unity.MLAgents.Policies;
using Unity.MLAgents.Sensors;

namespace Sylve
{
    // Cet adaptateur ML-Agents ne possède pas de réseau local. Le même comportement
    // "Sylve" est partagé par tous les agents et reçoit les actions calculées par PPO.
    public sealed class Apprenant : Agent
    {
        Arene poste;
        public static Apprenant Creer(Arene arene)
        {
            var obj=new GameObject("Agent ML-Agents");
            obj.SetActive(false);
            obj.transform.SetParent(arene.repere,false);
            var spec=obj.AddComponent<BehaviorParameters>();
            spec.BehaviorName="Sylve";
            spec.BehaviorType=BehaviorType.Default;
            spec.UseChildSensors=false;
            spec.UseChildActuators=false;
            spec.BrainParameters.VectorObservationSize=Corps.Observations;
            spec.BrainParameters.NumStackedVectorObservations=1;
            spec.BrainParameters.ActionSpec=ActionSpec.MakeContinuous(Corps.Actions);
            var agent=obj.AddComponent<Apprenant>();
            agent.poste=arene;
            agent.MaxStep=0;
            obj.SetActive(true);
            return agent;
        }

        public override void OnEpisodeBegin() => poste.Repartir();
        public override void CollectObservations(VectorSensor sensor)
        {
            if(poste.regles!=null)sensor.AddObservation(poste.Observer());
            else sensor.AddObservation(new float[Corps.Observations]);
        }
        public override void OnActionReceived(ActionBuffers sortie)
        {
            var v=sortie.ContinuousActions;
            if(v.Length!=Corps.Actions||Academy.Instance.StepCount==0)return;
            for(int j=0;j<v.Length;j++)poste.commandes[j]=v[j];
            poste.Commander();
        }
    }
}
