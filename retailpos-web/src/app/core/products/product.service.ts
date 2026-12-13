
import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_BASE_URL } from '../api.config';
import { StoreProductDto } from './product.models';

@Injectable({
  providedIn: 'root'
})
export class ProductService {
  private readonly http = inject(HttpClient);

  // Lấy danh sách sản phẩm theo cửa hàng
  getProducts(
    storeCode: string
  ): Observable<StoreProductDto[]> {
    return this.http.get<StoreProductDto[]>(
      `${API_BASE_URL}/api/stores/${encodeURIComponent(storeCode)}/products`
    );
  }

  // Tìm một sản phẩm bằng mã vạch
  getByBarcode(
    storeCode: string,
    barcode: string
  ): Observable<StoreProductDto> {
    return this.http.get<StoreProductDto>(
      `${API_BASE_URL}/api/stores/${encodeURIComponent(storeCode)}/products/barcode/${encodeURIComponent(barcode)}`
    );
  }
}
