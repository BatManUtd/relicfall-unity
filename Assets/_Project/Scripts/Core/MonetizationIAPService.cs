using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_PURCHASING
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;
#endif

namespace Relicfall.Core
{
    [Serializable]
    public struct StoreProductInfo
    {
        public string productId;
        public string title;
        public string subtitle;
        public string fallbackPrice;
        public int fuelCells;
        public int reviveCores;
        public int relicTokens;
        public int aetherShards;
    }

    /// <summary>
    /// Cross-platform In-App Purchase service bridging Apple StoreKit 2 (iOS/iPadOS)
    /// and Google Play Billing Library (Android) via Unity IAP.
    /// Gracefully enters Offline Mode without blocking or nagging the player.
    /// </summary>
    public sealed class MonetizationIAPService : MonoBehaviour
#if UNITY_PURCHASING
        , IDetailedStoreListener
#endif
    {
        public static readonly StoreProductInfo[] Catalog =
        {
            new() { productId = "com.relicfall.fuel.10", title = "10 Fuel Cells", subtitle = "Instant expedition attempts", fallbackPrice = "$0.99", fuelCells = 10 },
            new() { productId = "com.relicfall.fuel.30", title = "30 Fuel Cells + Bonus", subtitle = "Marathon pack + 2 Revive Cores", fallbackPrice = "$2.49", fuelCells = 30, reviveCores = 2 },
            new() { productId = "com.relicfall.revives.5", title = "5 Revive Cores", subtitle = "Mid-boss resurrection with 100% Ultimate", fallbackPrice = "$1.99", reviveCores = 5 },
            new() { productId = "com.relicfall.tokens.600", title = "600 Relic Tokens", subtitle = "Recruit elite Drifters & cosmetic skins", fallbackPrice = "$4.99", relicTokens = 600 },
            new() { productId = "com.relicfall.bundle.frontier", title = "Frontier Commander Cache", subtitle = "1,500 Tokens • 25 Cells • 6 Revives • 1,200 Shards", fallbackPrice = "$9.99", fuelCells = 25, reviveCores = 6, relicTokens = 1500, aetherShards = 1200 },
        };

        private OfflineSaveService _saveService;
        private readonly Dictionary<string, StoreProductInfo> _lookup = new();

#if UNITY_PURCHASING
        private IStoreController _storeController;
#endif

        public bool IsOnline => Application.internetReachability != NetworkReachability.NotReachable;
        public event Action<string, bool, string> OnPurchaseCompleted;

        public void Initialize(OfflineSaveService saveService)
        {
            _saveService = saveService;
            foreach (var p in Catalog) _lookup[p.productId] = p;

#if UNITY_PURCHASING
            if (IsOnline)
            {
                var builder = ConfigurationBuilder.Instance(StandardPurchasingModule.Instance());
                foreach (var p in Catalog)
                {
                    builder.AddProduct(p.productId, ProductType.Consumable);
                }
                UnityPurchasing.Initialize(this, builder);
            }
#endif
        }

        public void PurchaseProduct(string productId)
        {
            if (!_lookup.TryGetValue(productId, out var info))
            {
                OnPurchaseCompleted?.Invoke(productId, false, "Unknown SKU.");
                return;
            }

            if (!IsOnline)
            {
                OnPurchaseCompleted?.Invoke(productId, false, "Connect to the internet to complete Store purchases. Offline play remains unrestricted.");
                return;
            }

#if UNITY_PURCHASING
            if (_storeController != null)
            {
                _storeController.InitiatePurchase(productId);
                return;
            }
#endif
            // Editor / local sandbox fulfillment fallback
            FulfillGrant(info);
            OnPurchaseCompleted?.Invoke(productId, true, $"{info.title} added to your Frontier Vault.");
        }

        private void FulfillGrant(StoreProductInfo info)
        {
            _saveService?.ApplyIAPGrant(info.fuelCells, info.reviveCores, info.relicTokens, info.aetherShards);
        }

#if UNITY_PURCHASING
        public void OnInitialized(IStoreController controller, IExtensionProvider extensions)
        {
            _storeController = controller;
        }

        public void OnInitializeFailed(InitializationFailureReason error) => Debug.LogWarning($"[IAP] Init failed: {error}");
        public void OnInitializeFailed(InitializationFailureReason error, string message) => Debug.LogWarning($"[IAP] Init failed: {error} ({message})");

        public PurchaseProcessingResult ProcessPurchase(PurchaseEventArgs args)
        {
            string id = args.purchasedProduct.definition.id;
            if (_lookup.TryGetValue(id, out var info))
            {
                FulfillGrant(info);
                OnPurchaseCompleted?.Invoke(id, true, $"{info.title} added to your Frontier Vault.");
            }
            return PurchaseProcessingResult.Complete;
        }

        public void OnPurchaseFailed(Product product, PurchaseFailureReason failureReason)
        {
            OnPurchaseCompleted?.Invoke(product.definition.id, false, $"Purchase cancelled: {failureReason}");
        }

        public void OnPurchaseFailed(Product product, PurchaseFailureDescription failureDescription)
        {
            OnPurchaseCompleted?.Invoke(product.definition.id, false, failureDescription.message);
        }
#endif
    }
}
