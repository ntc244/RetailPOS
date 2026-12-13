
import { StoreProductDto } from '../products/product.models';

export interface CartItem {
  product: StoreProductDto;
  quantity: number;
}
