using UnityEngine;
using FindTheLover.Audio;
using FindTheLover.Audio.Data;
using FindTheLover.Core;
using FindTheLover.UI;
using FindTheLover.UI.Data;

namespace FindTheLover.Items
{
    /// <summary>
    /// Logic & Presentation Layer: Physical Gold Coin drop spawned by defeated enemies.
    /// Pops in a short parabolic arc, rests visibly on the ground (sortingOrder = -2 behind Quene),
    /// and magnetically flies into Quene when she walks nearby, crediting PlayerGoldWallet with SFX + floating "+XG".
    /// </summary>
    public class GoldCoinDrop : MonoBehaviour
    {
        [Header("Magnet & Motion Tuning")]
        [SerializeField] private float _magnetRadius = 4.6f;
        [SerializeField] private float _collectRadius = 0.95f;
        [SerializeField] private float _magnetSpeed = 12.5f;
        [SerializeField] private float _pickupGraceDelay = 0.32f;
        [SerializeField] private float _maxLifetime = 90f;

        private int _goldValue = 5;
        private Vector3 _launchVelocity;
        private float _groundY;
        private float _spawnTime;
        private bool _hasLanded;
        private bool _isCollected;
        private Transform _playerTransform;
        private SpriteRenderer _spriteRenderer;
        private float _bobPhase;

        private static Sprite _cachedFallbackCoinSprite;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _cachedFallbackCoinSprite = null;
        }

        /// <summary>
        /// Spawns a physical GoldCoinDrop at <paramref name="spawnPosition"/> with an outward pop trajectory.
        /// </summary>
        public static GoldCoinDrop SpawnCoin(Vector3 spawnPosition, int goldValue, Vector3 launchVelocity)
        {
            GameObject go = new GameObject($"GoldCoinDrop_{goldValue}G");
            go.transform.position = spawnPosition;

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ResolveGoldCoinSprite();
            sr.sortingOrder = -2; // Always renders cleanly beneath Quene's feet & character sprite
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            go.transform.localScale = Vector3.one * 0.52f;

            GoldCoinDrop coin = go.AddComponent<GoldCoinDrop>();
            coin.Initialize(goldValue, launchVelocity, sr);
            return coin;
        }

        private void Initialize(int goldValue, Vector3 launchVelocity, SpriteRenderer sr)
        {
            _goldValue = Mathf.Max(1, goldValue);
            _launchVelocity = launchVelocity;
            _spriteRenderer = sr;
            _spawnTime = Time.time;
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);
            _groundY = SampleGroundHeight(transform.position) + 0.24f;
        }

        private void Update()
        {
            if (_isCollected) return;

            float elapsed = Time.time - _spawnTime;
            if (elapsed >= _maxLifetime)
            {
                Destroy(gameObject);
                return;
            }

            // Face main camera like all 2.5D world sprites
            if (Camera.main != null)
            {
                Vector3 camForward = Camera.main.transform.forward;
                camForward.y = 0f;
                if (camForward.sqrMagnitude > 0.001f)
                {
                    transform.forward = camForward.normalized;
                }
            }

            // 1. Parabolic launch bounce until touching ground
            if (!_hasLanded)
            {
                _launchVelocity.y -= 18f * Time.deltaTime;
                transform.position += _launchVelocity * Time.deltaTime;
                _groundY = SampleGroundHeight(transform.position) + 0.24f;

                if (transform.position.y <= _groundY && _launchVelocity.y <= 0f)
                {
                    Vector3 p = transform.position;
                    p.y = _groundY;
                    transform.position = p;
                    _hasLanded = true;
                }
            }

            // 2. Locate Quene and apply magnetic attraction once grace delay passes
            if (_playerTransform == null)
            {
                GameObject player = GameObject.Find("Quene_Player") ?? GameObject.FindGameObjectWithTag("Player");
                if (player != null) _playerTransform = player.transform;
            }

            if (_playerTransform != null && elapsed >= _pickupGraceDelay)
            {
                Vector3 target = _playerTransform.position + Vector3.up * 0.75f;
                float dist = Vector3.Distance(transform.position, target);

                if (dist <= _collectRadius)
                {
                    CollectCoin();
                    return;
                }

                if (dist <= _magnetRadius)
                {
                    _hasLanded = true;
                    float pullSpeed = _magnetSpeed * Mathf.Lerp(1.8f, 1.0f, dist / _magnetRadius);
                    transform.position = Vector3.MoveTowards(transform.position, target, pullSpeed * Time.deltaTime);
                    return;
                }
            }

            // 3. Gentle idle bob & subtle golden pulse while resting on ground
            if (_hasLanded)
            {
                Vector3 p = transform.position;
                p.y = _groundY + Mathf.Sin(Time.time * 4.2f + _bobPhase) * 0.08f;
                transform.position = p;
            }
        }

        private void CollectCoin()
        {
            if (_isCollected) return;
            _isCollected = true;

            PlayerGoldWallet wallet = PlayerGoldWallet.EnsureInstance();
            wallet.AddGold(_goldValue);

            AudioManager.Instance?.PlaySfx(SoundEffectId.GoldCoin);
            DamageNumberSpawner.Instance?.SpawnText($"+{_goldValue}G", transform.position + Vector3.up * 0.45f, DamagePopupStyle.Harvest);

            Destroy(gameObject);
        }

        private static float SampleGroundHeight(Vector3 pos)
        {
            if (Terrain.activeTerrain != null)
            {
                return Terrain.activeTerrain.SampleHeight(pos) + Terrain.activeTerrain.transform.position.y;
            }
            return 0f;
        }

        private static Sprite ResolveGoldCoinSprite()
        {
            if (GameDataManager.Instance != null && GameDataManager.Instance.MasterCatalog != null)
            {
                ItemDataSO coinData = GameDataManager.Instance.MasterCatalog.GetItemById("gold_coin");
                if (coinData != null && coinData.icon != null)
                {
                    return coinData.icon;
                }
            }

            if (_cachedFallbackCoinSprite == null)
            {
                Texture2D tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
                tex.filterMode = FilterMode.Point;
                Color goldOuter = new Color(0.86f, 0.58f, 0.08f, 1f);
                Color goldInner = new Color(1.00f, 0.86f, 0.24f, 1f);
                Color glint = new Color(1.00f, 0.98f, 0.78f, 1f);

                for (int y = 0; y < 32; y++)
                {
                    for (int x = 0; x < 32; x++)
                    {
                        float dx = (x - 15.5f) / 13f;
                        float dy = (y - 15.5f) / 13f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        if (r > 1f) tex.SetPixel(x, y, Color.clear);
                        else if (r > 0.78f) tex.SetPixel(x, y, goldOuter);
                        else if (dx < -0.1f && dy > 0.15f && r < 0.55f) tex.SetPixel(x, y, glint);
                        else tex.SetPixel(x, y, goldInner);
                    }
                }
                tex.Apply();
                _cachedFallbackCoinSprite = Sprite.Create(tex, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f), 64f);
            }

            return _cachedFallbackCoinSprite;
        }
    }
}
