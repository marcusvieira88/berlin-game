using Stralau.Characters;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>
    /// Nele at Kap Frida making coffee: she turns to the espresso machine on the back counter and works it with both
    /// hands, turns back with a cup and sets it on the counter, again and again. When you talk to her she stops and
    /// faces you.
    /// </summary>
    [DefaultExecutionOrder(600)]
    public class Barista : MonoBehaviour
    {
        Npc npc; Humanoid body;
        float machineYaw, roomYaw, t;
        bool hasCup;
        public void Init(float yawToMachine) { machineYaw = yawToMachine; }

        void Start()
        {
            npc = GetComponent<Npc>();
            body = npc != null ? npc.Body : GetComponent<Humanoid>();
            roomYaw = transform.eulerAngles.y;
            t = Random.Range(0f, 3f);
        }

        void LateUpdate()
        {
            if (body == null || body.Body == null) return;
            var gm = GameManager.I;
            if (gm != null && gm.Talking == npc) { if (hasCup) { body.PutDown(); hasCup = false; } return; }
            if (gm != null && gm.Player != null && (gm.Player.transform.position - transform.position).sqrMagnitude > 60f * 60f) return;
            t += Time.deltaTime;
            float cycle = t % 9f;
            // 0-1 turn to the machine, 1-5 make the coffee, 5-6 turn back with the cup, 6-8 put it down, 8-9 look up
            float turn = cycle < 1f ? cycle : cycle < 5f ? 1f : cycle < 6f ? 6f - cycle : 0f;
            float yaw = Mathf.LerpAngle(0f, Mathf.DeltaAngle(roomYaw, machineYaw), Mathf.SmoothStep(0, 1, turn));
            body.Body.localRotation = Quaternion.Euler(0, yaw, 0);
            if (cycle >= 5f && cycle < 8f && !hasCup) { body.Hold(Humanoid.Prop.Cup, new Color(0.16f, 0.3f, 0.28f), 999f); hasCup = true; }
            if ((cycle < 5f || cycle >= 8f) && hasCup) { body.PutDown(); hasCup = false; }
            if (cycle >= 1f && cycle < 5f)
            {
                // both hands at the machine: tamping, locking the portafilter, steaming the milk
                float w = Mathf.Sin(t * 5f);
                body.ArmL.localRotation = Quaternion.Euler(-55f + w * 6f, 0, 8f);
                body.ArmR.localRotation = Quaternion.Euler(-60f - w * 8f, 0, -8f);
                if (body.ElbowL) body.ElbowL.localRotation = Quaternion.Euler(-45f, 0, 0);
                if (body.ElbowR) body.ElbowR.localRotation = Quaternion.Euler(-40f + w * 10f, 0, 0);
            }
            else if (cycle >= 6f && cycle < 8f)
            {
                // reaching over the counter to set the cup down
                float reach = Mathf.Sin((cycle - 6f) / 2f * Mathf.PI);
                body.ArmR.localRotation = Quaternion.Euler(-30f - reach * 40f, 0, -6f);
                if (body.ElbowR) body.ElbowR.localRotation = Quaternion.Euler(-70f + reach * 45f, 0, 0);
            }
        }
    }
}
