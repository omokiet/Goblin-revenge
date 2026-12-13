using GoblinRevenge.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.UI
{
    [DefaultExecutionOrder(-100)]
    public class GameUi : MonoBehaviour
    {
        [SerializeField] private UiThemeSO theme;
        [SerializeField] private RewardPoolSO rewardPool;

        public static GameUi Instance { get; private set; }

        public UiThemeSO Theme => theme;
        public RewardPoolSO RewardPool => rewardPool;
        public InventoryMenu Inventory { get; private set; }
        public RewardMenu Reward { get; private set; }
        public PenaltyMenu Penalty { get; private set; }
        public ConfirmDialog Confirm { get; private set; }
        public CardMenu Cards { get; private set; }
        public TileTypePicker TilePicker { get; private set; }
        public ShopMenu Shop { get; private set; }
        public RunResultScreen Result { get; private set; }

        public static bool IsModalOpen =>
            Instance != null
            && ((Instance.Inventory != null && Instance.Inventory.IsOpen)
                || (Instance.Reward != null && Instance.Reward.IsOpen)
                || (Instance.Penalty != null && Instance.Penalty.IsOpen)
                || (Instance.Confirm != null && Instance.Confirm.IsOpen)
                || (Instance.Cards != null && Instance.Cards.IsOpen)
                || (Instance.TilePicker != null && Instance.TilePicker.IsOpen)
                || (Instance.Shop != null && Instance.Shop.IsOpen)
                || (Instance.Result != null && Instance.Result.IsOpen));

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (theme != null)
            {
                if (theme.SfxLibrary != null)
                {
                    GoblinRevenge.Core.Sfx.Library = theme.SfxLibrary;
                }

                GoblinRevenge.Core.Music.SetLibrary(theme.BoardMusic, theme.CombatMusic, theme.MainMenuMusic);
            }

            Inventory = GetComponent<InventoryMenu>();
            if (Inventory == null)
            {
                Inventory = gameObject.AddComponent<InventoryMenu>();
            }

            Reward = GetComponent<RewardMenu>();
            if (Reward == null)
            {
                Reward = gameObject.AddComponent<RewardMenu>();
            }

            Penalty = GetComponent<PenaltyMenu>();
            if (Penalty == null)
            {
                Penalty = gameObject.AddComponent<PenaltyMenu>();
            }

            Confirm = GetComponent<ConfirmDialog>();
            if (Confirm == null)
            {
                Confirm = gameObject.AddComponent<ConfirmDialog>();
            }

            Cards = GetOrAdd<CardMenu>();
            TilePicker = GetOrAdd<TileTypePicker>();
            Shop = GetOrAdd<ShopMenu>();
            Result = GetOrAdd<RunResultScreen>();

            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private T GetOrAdd<T>() where T : Component
        {
            T component = GetComponent<T>();
            return component != null ? component : gameObject.AddComponent<T>();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                Instance = null;
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Inventory != null)
            {
                Inventory.Close();
            }

            if (Confirm != null)
            {
                Confirm.Close();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }
    }
}
