
using UnityEngine;

public class ResourceWalletTest : MonoBehaviour
{
    [ContextMenu("Run Resource Wallet Tests")]
    private void RunTests()
    {
        ResourceWallet wallet = new ResourceWallet(
            new ResourceCost(500, 300, 200, 100)
        );

        int eventCount = 0;
        wallet.OnResourcesChanged += () => eventCount++;

        // TEST 1: Yeterli kaynakla harcama
        bool test1 = wallet.TrySpend(
            new ResourceCost(200, 150, 100, 0)
        );

        Check(
            "Valid purchase",
            test1 &&
            wallet.Wood == 300 &&
            wallet.Stone == 150 &&
            wallet.Gold == 100
        );

        // TEST 2: Yetersiz kaynakta hicbir sey harcanmamali
        bool test2 = wallet.TrySpend(
            new ResourceCost(100, 200, 50, 0)
        );

        Check(
            "Atomic transaction",
            !test2 &&
            wallet.Wood == 300 &&
            wallet.Stone == 150 &&
            wallet.Gold == 100
        );

        // TEST 3: Negatif maliyet reddedilmeli
        bool test3 = wallet.TrySpend(
            new ResourceCost(-100, 0, 0, 0)
        );

        Check(
            "Negative cost rejected",
            !test3 && wallet.Wood == 300
        );

        // TEST 4: Kaynak ekleme
        bool test4 = wallet.TryAdd(ResourceType.Wood, 50);

        Check(
            "Resource addition",
            test4 && wallet.Wood == 350
        );

        // TEST 5: Gecersiz kaynak turu
        bool test5 = wallet.TryAdd((ResourceType)999, 100);

        Check(
            "Invalid resource type rejected",
            !test5
        );

        // TEST 6: Degisiklik bildirimi
        Check(
            "Resource change events",
            eventCount == 2
        );
    }

    private void Check(string name, bool passed)
    {
        if (passed)
            Debug.Log("[PASS] " + name);
        else
            Debug.LogError("[FAIL] " + name);
    }
}
