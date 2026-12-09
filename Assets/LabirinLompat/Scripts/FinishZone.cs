using UnityEngine;

namespace LabirinLompat
{
    public class FinishZone : MonoBehaviour
    {
        public GameManager manager;
        void OnTriggerEnter(Collider other) { Check(other); }
        void OnTriggerStay(Collider other) { Check(other); }
        void Check(Collider other)
        {
            if (manager != null && other.GetComponentInParent<PlayerMotor>() != null) manager.TryWin();
        }
    }
}
