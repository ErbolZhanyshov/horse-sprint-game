using System;
using UnityEngine;

namespace KyrgyzHorseRace
{
    public class KyrgyzHorseMasterDriver : MonoBehaviour
    {
        [Header("Animators")]
        public Animator horseAnimator;
        public Animator riderAnimator;

        [Header("State Controls")]
        [Range(0f, 1f)] public float speed = 0f;
        public bool isGalloping = false;

        private void Awake()
        {
            if (horseAnimator == null) horseAnimator = GetComponent<Animator>();
            if (riderAnimator == null)
            {
                var rider = transform.Find("spine.005/spine.006/Kyrgyz_Rider");
                if (rider != null) riderAnimator = rider.GetComponent<Animator>();
            }
        }

        private void Update()
        {
            if (horseAnimator != null)
            {
                horseAnimator.SetFloat("Vert", speed);
                horseAnimator.SetFloat("State", speed > 0.1f ? 1f : 0f);
            }

            if (riderAnimator != null)
            {
                riderAnimator.SetBool("IsGalloping", isGalloping || speed > 0.7f);
            }
        }

        public void SetIdle()
        {
            speed = 0f;
            isGalloping = false;
        }

        public void SetWalk()
        {
            speed = 0.5f;
            isGalloping = false;
        }

        public void SetGallop()
        {
            speed = 1.0f;
            isGalloping = true;
        }
    }
}
