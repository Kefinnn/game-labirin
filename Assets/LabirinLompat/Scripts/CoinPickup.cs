using UnityEngine;

namespace LabirinLompat
{
    public class CoinPickup : MonoBehaviour
    {
        public GameManager manager;
        public Transform visual;
        public float spinSpeed = 100f;
        private bool collected;
        void Update()
        {
            if (visual != null) visual.Rotate(0, spinSpeed * Time.deltaTime, 0, Space.Self);
        }
        void OnTriggerEnter(Collider other)
        {
            if (collected || manager == null || other.GetComponentInParent<PlayerMotor>() == null) return;
            collected = true;
            manager.CollectCoin();
            gameObject.SetActive(false);
        }
    }
}
