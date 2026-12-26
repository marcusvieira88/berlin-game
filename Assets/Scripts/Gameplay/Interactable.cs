using System;
using UnityEngine;

namespace Stralau.Gameplay
{
    /// <summary>Anything the player can look at and press [E] on.</summary>
    public class Interactable : MonoBehaviour
    {
        public Func<string> Prompt = () => "Use";
        public Action OnUse;
        public Func<bool> Available = () => true;

        public static Interactable Add(GameObject go, string prompt, Action onUse)
        {
            var i = go.AddComponent<Interactable>();
            i.Prompt = () => prompt;
            i.OnUse = onUse;
            return i;
        }

        public virtual void Use() => OnUse?.Invoke();
    }

    /// <summary>A hinged door. Optional key item; can be permanently locked with a message.</summary>
    public class Door : MonoBehaviour
    {
        public string KeyItem;            // null = not locked by key
        public string LockedMessage;      // shown when locked
        public bool Jammed;               // never opens (flavour)
        public float OpenAngle = 95f;
        public string Label = "door";
        bool open;
        public bool IsOpen => open;
        float angle;
        Interactable inter;

        void Start()
        {
            inter = gameObject.AddComponent<Interactable>();
            inter.Prompt = () => open ? $"Close {Label}" : $"Open {Label}";
            inter.OnUse = Toggle;
        }

        public void Toggle()
        {
            var gm = GameManager.I;
            if (!open && Jammed)
            {
                gm.Toast(LockedMessage ?? "It won't open.");
                Audio.Sfx.Play(Audio.Sfx.Locked, transform.position);
                return;
            }
            if (!open && !string.IsNullOrEmpty(KeyItem))
            {
                if (!gm.Has(KeyItem))
                {
                    gm.Toast(LockedMessage ?? "Locked.");
                    Audio.Sfx.Play(Audio.Sfx.Locked, transform.position);
                    return;
                }
                gm.Toast("Unlocked.");
                KeyItem = null;
            }
            open = !open;
            Audio.Sfx.Play(Audio.Sfx.Door, transform.position);
        }

        void Update()
        {
            float target = open ? OpenAngle : 0f;
            if (Mathf.Approximately(angle, target)) return;   // don't move the collider when idle
            angle = Mathf.MoveTowards(angle, target, 220f * Time.deltaTime);
            transform.localRotation = Quaternion.Euler(0, angle, 0);
        }
    }
}
