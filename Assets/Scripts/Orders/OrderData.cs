using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewOrder", menuName = "Order")]
public class OrderData : ScriptableObject
{
    public int id;
    public string message;
    public List<ProductQuantity> products = new List<ProductQuantity>();
    public double payment;
    public OrderDestiny destination;
    public const int SmallMax = 4;
    public const int MediumMax = 8;
    public int TotalSizeValue
    {
        get
        {
            int total = 0;
            foreach (ProductQuantity line in products)
            {
                if (line.product == null)
                {
                    continue;
                }
                total += line.product.sizeValue * line.quantity;
            }
            return total;
        }
    }

    public BoxSize IdealBoxSize
    {
        get
        {
            int total = TotalSizeValue;
            if (total <= SmallMax)
            {
                return BoxSize.Small;
            }
            if (total <= MediumMax)
            {
                return BoxSize.Medium;
            }
            return BoxSize.Large;
        }
    }
}

[System.Serializable]
public class ProductQuantity
{
    public ProductData product;
    public int quantity;
}
