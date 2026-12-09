using UnityEngine;
using FindTheLover.Core;
using FindTheLover.UI;
using FindTheLover.UI.Data;

namespace FindTheLover.Items
{
    /// <summary>
    /// Logic & Presentation Layer: Muck-style ground forageable pickup (Branch, Stone, Red Berries, Wild Mushroom).
    /// Displays an [E] PICK UP prompt via InteractPromptUI when Quene approaches, adds items into InventorySystem,
    /// spawns floating collection feedback, and despawns cleanly.
    /// </summary>
    public class ForageableGroundPickup : MonoBehaviour
    {
        [Header("Forage Blueprint")]
        [SerializeField] private ItemDataSO _itemData;
        [Min(1)][SerializeField] private int _quantity = 1;
        [SerializeField] private float _interactRadius = 2.8f;

        private Transform _playerTransform;
        private InventorySystem _playerInventory;
        private Vector3 _basePos;
        private float _bobPhase;
        private bool _inRange;
        private bool _collected;

        public ItemDataSO ItemData => _itemData;
        public int Quantity => _quantity;

        public void Initialize(ItemDataSO data, int quantity = 1)
        {
            _itemData = data;
            _quantity = Mathf.Max(1, quantity);
            _basePos = transform.position;
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);

            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null && _itemData != null && _itemData.icon != null)
            {
                sr.sprite = _itemData.icon;
            }
        }

        private void Start()
        {
            _basePos = transform.position;
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void OnDisable()
        {
            InteractPromptUI.HidePrompt(this);
            _inRange = false;
        }

        private void LateUpdate()
        {
            if (_collected) return;

            if (Camera.main != null)
            {
                transform.rotation = Camera.main.transform.rotation;
            }
            bool isHeavyStone = _itemData != null && _itemData.itemId != null && _itemData.itemId.ToLowerInvariant().Contains("stone");
            float bobAmp = isHeavyStone ? 0f : 0.025f;
            transform.position = _basePos + Vector3.up * (bobAmp * Mathf.Sin(Time.time * 2.4f + _bobPhase));
        }

        private void Update()
        {
            if (_collected || _itemData == null) return;

            if (GameModalState.IsAnyModalBlockingGameplay)
            {
                if (_inRange)
                {
                    InteractPromptUI.HidePrompt(this);
                    _inRange = false;
                }
                return;
            }

            if (_playerTransform == null)
            {
                GameObject p = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
                if (p != null)
                {
                    _playerTransform = p.transform;
                    _playerInventory = p.GetComponentInChildren<InventorySystem>() ?? p.GetComponentInParent<InventorySystem>();
                }
                if (_playerTransform == null) return;
            }

            Vector3 a = _basePos;
            Vector3 b = _playerTransform.position;
            float flatDist = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

            if (flatDist <= _interactRadius)
            {
                _inRange = true;
                string keyLabel = GameSettingsManager.GetInteractKeyLabel();
                string itemLabel = _itemData.itemName.ToUpperInvariant();
                string objectiveHint = ObjectiveTrackerUI.Instance != null
                    ? ObjectiveTrackerUI.Instance.GetObjectiveSuffixForPickup(_itemData)
                    : string.Empty;
                InteractPromptUI.ShowPrompt(this, $"[{keyLabel}] COLLECT {itemLabel}{objectiveHint}", new Color(0.55f, 0.96f, 0.45f, 0.98f));

                if (GameSettingsManager.WasInteractPressedThisFrame())
                {
                    TryCollect(_playerInventory);
                }
            }
            else if (_inRange)
            {
                _inRange = false;
                InteractPromptUI.HidePrompt(this);
            }
        }

        /// <summary>
        /// Adds this forageable pickup into the target inventory and destroys the world pickup object.
        /// </summary>
        public bool TryCollect(InventorySystem targetInventory)
        {
            if (_collected || _itemData == null || targetInventory == null) return false;

            if (!targetInventory.AddItem(_itemData, _quantity)) return false;

            _collected = true;
            InteractPromptUI.HidePrompt(this);

            DamageNumberSpawner.Instance?.SpawnText(
                $"+{_quantity} {_itemData.itemName}",
                _basePos + Vector3.up * 0.9f,
                DamagePopupStyle.Heal);

            Destroy(gameObject);
            return true;
        }
    }
}
