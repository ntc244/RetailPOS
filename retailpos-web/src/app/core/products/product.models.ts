
export interface StoreProductDto {
  productId: number;
  sku: string;
  productName: string;
  categoryName: string | null;
  unitName: string;
  primaryBarcode: string | null;
  sellingPrice: number | null;
  currencyCode: string;
  quantityOnHand: number;
}
