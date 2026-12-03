using UnityEngine;

[CreateAssetMenu(fileName = "New Product", menuName = "Product")]
public class ProductData : ScriptableObject
{
    public int id;
    public string productName;
    public Sprite icon;
    public double price;
    [Tooltip("1 = small, 2 = medium, 3 = large")]
    [Range(1, 3)] public int sizeValue = 1;
}
