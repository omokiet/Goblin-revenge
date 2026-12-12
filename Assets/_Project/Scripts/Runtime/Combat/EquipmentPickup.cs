using GoblinRevenge.Board;
using GoblinRevenge.Data;
using UnityEngine;

namespace GoblinRevenge.Combat
{
    /// <summary>
    /// Vật phẩm trang bị rơi trên sàn khi quái chết (Mũ, Giáp, Găng tay).
    /// Player chạm vào sẽ tự động mặc vào ô tương ứng trong RunInventory và cộng chỉ số ngay lập tức.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class EquipmentPickup : MonoBehaviour
    {
        private static readonly Color PickupPopupColor = new Color(1f, 0.86f, 0.28f);

        [Header("Dữ liệu trang bị")]
        [SerializeField] private EquipmentDataSO equipmentData;

        [Header("Hiển thị")]
        [SerializeField] private SpriteRenderer iconRenderer;
        [SerializeField] private float targetWorldSize = 0.85f;
        [SerializeField] private float bobAmplitude = 0.1f;
        [SerializeField] private float bobSpeed = 3.2f;
        [SerializeField] private float dropPopDuration = 0.25f;
        [SerializeField] private float dropPopHeight = 0.5f;

        [Header("Thu thập")]
        [SerializeField] private float pickupDelay = 0.45f;

        private Vector3 basePosition;
        private float spawnTime;
        private bool collected;

        public EquipmentDataSO EquipmentData => equipmentData;
        public bool IsCollected => collected;

        private void Awake()
        {
            if (iconRenderer == null)
            {
                iconRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            ApplyVisual();
        }

        private void OnEnable()
        {
            basePosition = transform.position;
            spawnTime = Time.time;
        }

        private void Update()
        {
            if (collected)
            {
                return;
            }

            float age = Time.time - spawnTime;
            float offsetY;
            if (dropPopDuration > 0f && age < dropPopDuration)
            {
                float t = age / dropPopDuration;
                offsetY = Mathf.Sin(t * Mathf.PI) * dropPopHeight;
            }
            else
            {
                offsetY = Mathf.Sin((age - dropPopDuration) * bobSpeed) * bobAmplitude;
            }

            transform.position = basePosition + new Vector3(0f, offsetY, 0f);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryPickupFromTrigger(other);
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            TryPickupFromTrigger(other);
        }

        private void TryPickupFromTrigger(Collider2D other)
        {
            if (collected || other == null || Time.time - spawnTime < pickupDelay)
            {
                return;
            }

            PlayerController player = other.GetComponentInParent<PlayerController>();
            if (player == null || player.currentHP <= 0f)
            {
                return;
            }

            TryCollect(player);
        }

        /// <summary>Gán dữ liệu trang bị và cập nhật icon hiển thị.</summary>
        public void Configure(EquipmentDataSO data)
        {
            equipmentData = data;
            ApplyVisual();
        }

        /// <summary>Thực hiện nhặt trang bị vào kho run hiện tại và áp dụng chỉ số lên Player.</summary>
        public bool TryCollect(PlayerController player)
        {
            if (collected || equipmentData == null)
            {
                return false;
            }

            collected = true;
            GoblinRevenge.Core.Sfx.Play(GoblinRevenge.Core.SfxId.EquipPickup);
            EquipmentDataSO previous = BoardRunState.Inventory.Equip(equipmentData);
            if (player != null)
            {
                player.ApplyEquipmentPickedUp(equipmentData, previous);
            }

            string popupText = previous == equipmentData
                ? $"Đã có {equipmentData.DisplayName}"
                : $"+{equipmentData.DisplayName} ({equipmentData.Description})";
            CombatDamageEvents.RaisePopupText(transform.position + Vector3.up * 0.9f, popupText, PickupPopupColor);
            Debug.Log($"[EquipmentPickup] Đã nhặt trang bị: {equipmentData.DisplayName} ({equipmentData.Description})", this);

            if (Application.isPlaying)
            {
                Destroy(gameObject);
            }
            else
            {
                gameObject.SetActive(false);
            }

            return true;
        }

        /// <summary>
        /// Quái chết: tung tỉ lệ rơi theo EnemyDataSO rồi tạo pickup. Món rơi luôn là enemyData.DropEquipment
        /// (ghi đè dữ liệu gắn sẵn trong prefab) để chỉ có 1 nguồn quyết định món đồ.
        /// </summary>
        public static EquipmentPickup TryDrop(EnemyDataSO enemyData, GameObject pickupPrefab, Vector3 position)
        {
            if (enemyData == null || enemyData.DropEquipment == null || enemyData.DropChance <= 0f || pickupPrefab == null)
            {
                return null;
            }

            if (BoardRunState.Inventory.HasEquipment(enemyData.DropEquipment) || HasPendingPickupInScene(enemyData.DropEquipment))
            {
                return null;
            }

            if (Random.value >= enemyData.DropChance)
            {
                return null;
            }

            GameObject instance = Instantiate(pickupPrefab, position, Quaternion.identity);
            EquipmentPickup pickup = instance.GetComponent<EquipmentPickup>();
            if (pickup != null)
            {
                pickup.Configure(enemyData.DropEquipment);
            }

            Debug.Log($"[EquipmentPickup] {enemyData.DisplayName} rơi trang bị: {enemyData.DropEquipment.DisplayName}");
            return pickup;
        }

        public static bool HasAnyPendingInScene()
        {
            EquipmentPickup[] pickups = FindObjectsByType<EquipmentPickup>();
            for (int i = 0; i < pickups.Length; i++)
            {
                if (pickups[i] != null && !pickups[i].IsCollected)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasPendingPickupInScene(EquipmentDataSO data)
        {
            EquipmentPickup[] pickups = FindObjectsByType<EquipmentPickup>();
            for (int i = 0; i < pickups.Length; i++)
            {
                EquipmentPickup pickup = pickups[i];
                if (pickup != null && !pickup.IsCollected && pickup.EquipmentData == data)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Tự động thu thập mọi trang bị còn rơi trên sàn trước khi rời phòng chiến đấu.</summary>
        public static int CollectAllInScene(PlayerController player)
        {
            EquipmentPickup[] pickups = FindObjectsByType<EquipmentPickup>();
            int count = 0;
            for (int i = 0; i < pickups.Length; i++)
            {
                EquipmentPickup pickup = pickups[i];
                if (pickup != null && !pickup.IsCollected && pickup.TryCollect(player))
                {
                    count++;
                }
            }

            return count;
        }

        private void ApplyVisual()
        {
            if (iconRenderer == null || equipmentData == null || equipmentData.Icon == null)
            {
                return;
            }

            iconRenderer.sprite = equipmentData.Icon;
            if (targetWorldSize > 0f)
            {
                Vector3 boundsSize = equipmentData.Icon.bounds.size;
                float largest = Mathf.Max(boundsSize.x, boundsSize.y);
                if (largest > 0.0001f)
                {
                    iconRenderer.transform.localScale = Vector3.one * (targetWorldSize / largest);
                }
            }
        }
    }
}
