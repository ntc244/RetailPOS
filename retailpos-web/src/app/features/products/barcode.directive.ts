import { Directive, ElementRef, Input, OnChanges } from '@angular/core';

import JsBarcode from 'jsbarcode';

export type SupportedBarcodeFormat = 'CODE128' | 'EAN13' | 'UPC';

export interface BarcodeValidationResult {
  valid: boolean;
  format: SupportedBarcodeFormat | null;
  normalizedValue: string;
  error: string;
}

export function normalizeBarcodeType(
  rawType: string | null | undefined,
): SupportedBarcodeFormat | null {
  const cleaned = (rawType ?? '').trim().toUpperCase().replace(/[\s_-]+/g, '');

  if (!cleaned || cleaned === 'CODE128') {
    return 'CODE128';
  }

  if (cleaned === 'EAN13') {
    return 'EAN13';
  }

  if (cleaned === 'UPC' || cleaned === 'UPCA') {
    return 'UPC';
  }

  return null;
}

function isValidEan13Checksum(digits: string): boolean {
  let sum = 0;
  for (let i = 0; i < 12; i++) {
    const digit = digits.charCodeAt(i) - 48;
    sum += i % 2 === 0 ? digit : digit * 3;
  }
  const expectedCheckDigit = (10 - (sum % 10)) % 10;
  return expectedCheckDigit === digits.charCodeAt(12) - 48;
}

function isValidUpcAChecksum(digits: string): boolean {
  let sum = 0;
  for (let i = 0; i < 11; i++) {
    const digit = digits.charCodeAt(i) - 48;
    sum += i % 2 === 0 ? digit * 3 : digit;
  }
  const expectedCheckDigit = (10 - (sum % 10)) % 10;
  return expectedCheckDigit === digits.charCodeAt(11) - 48;
}

export function validateBarcodeForPrint(
  rawValue: string | null | undefined,
  rawType: string | null | undefined,
): BarcodeValidationResult {
  const value = (rawValue ?? '').trim();

  if (!value) {
    return {
      valid: false,
      format: null,
      normalizedValue: '',
      error: 'Sản phẩm chưa có mã vạch.',
    };
  }

  const format = normalizeBarcodeType(rawType);
  if (!format) {
    return {
      valid: false,
      format: null,
      normalizedValue: value,
      error: `Loại mã vạch "${rawType}" chưa được hỗ trợ. Chỉ hỗ trợ CODE128, EAN-13 hoặc UPC.`,
    };
  }

  if (format === 'CODE128') {
    if (!/^[\x20-\x7E]+$/.test(value)) {
      return {
        valid: false,
        format,
        normalizedValue: value,
        error: 'Mã CODE128 chỉ được chứa ký tự ASCII tiêu chuẩn (không dấu tiếng Việt).',
      };
    }

    return {
      valid: true,
      format,
      normalizedValue: value,
      error: '',
    };
  }

  if (format === 'EAN13') {
    if (!/^\d{13}$/.test(value)) {
      return {
        valid: false,
        format,
        normalizedValue: value,
        error: 'Mã EAN-13 phải gồm đúng 13 chữ số.',
      };
    }

    if (!isValidEan13Checksum(value)) {
      return {
        valid: false,
        format,
        normalizedValue: value,
        error: 'Mã EAN-13 có chữ số kiểm tra (checksum) không hợp lệ.',
      };
    }

    return {
      valid: true,
      format,
      normalizedValue: value,
      error: '',
    };
  }

  // UPC (UPC-A)
  if (!/^\d{12}$/.test(value)) {
    return {
      valid: false,
      format,
      normalizedValue: value,
      error: 'Mã UPC (UPC-A) phải gồm đúng 12 chữ số.',
    };
  }

  if (!isValidUpcAChecksum(value)) {
    return {
      valid: false,
      format,
      normalizedValue: value,
      error: 'Mã UPC có chữ số kiểm tra (checksum) không hợp lệ.',
    };
  }

  return {
    valid: true,
    format,
    normalizedValue: value,
    error: '',
  };
}

export type BarcodeLabelSize = '40x30' | '50x30' | '60x40';

interface BarcodeRenderLayout {
  barWidth: number;
  height: number;
  fontSize: number;
  sideMargin: number;
}

@Directive({
  selector: 'svg[appBarcode]',
  standalone: true,
})
export class BarcodeDirective implements OnChanges {
  @Input({ required: true })
  appBarcode = '';

  @Input()
  appBarcodeType: string | null | undefined = 'CODE128';

  @Input()
  appBarcodeSize: BarcodeLabelSize | string = '50x30';

  constructor(private readonly element: ElementRef<SVGSVGElement>) {}

  private resolveBarLayout(
    format: SupportedBarcodeFormat,
    value: string,
  ): BarcodeRenderLayout {
    if (this.appBarcodeSize === '40x30') {
      if (format === 'EAN13' || format === 'UPC') {
        return { barWidth: 1.0, height: 34, fontSize: 9, sideMargin: 10 };
      }

      if (value.length <= 8) {
        return { barWidth: 0.9, height: 34, fontSize: 9, sideMargin: 8 };
      }

      if (value.length <= 12) {
        return { barWidth: 0.72, height: 34, fontSize: 9, sideMargin: 6 };
      }

      return { barWidth: 0.65, height: 34, fontSize: 9, sideMargin: 6 };
    }

    if (this.appBarcodeSize === '60x40') {
      if (format === 'EAN13' || format === 'UPC') {
        return { barWidth: 1.5, height: 50, fontSize: 12, sideMargin: 14 };
      }

      if (value.length <= 8) {
        return { barWidth: 1.4, height: 50, fontSize: 12, sideMargin: 14 };
      }

      if (value.length <= 12) {
        return { barWidth: 1.05, height: 50, fontSize: 12, sideMargin: 12 };
      }

      if (value.length <= 16) {
        return { barWidth: 0.88, height: 50, fontSize: 12, sideMargin: 10 };
      }

      return { barWidth: 0.78, height: 50, fontSize: 11, sideMargin: 8 };
    }

    // Mac dinh: tem 50 x 30 mm
    if (format === 'EAN13' || format === 'UPC') {
      return { barWidth: 1.2, height: 38, fontSize: 10, sideMargin: 12 };
    }

    if (value.length <= 8) {
      return { barWidth: 1.15, height: 38, fontSize: 10, sideMargin: 10 };
    }

    if (value.length <= 12) {
      return { barWidth: 0.9, height: 38, fontSize: 10, sideMargin: 8 };
    }

    if (value.length <= 16) {
      return { barWidth: 0.72, height: 38, fontSize: 10, sideMargin: 8 };
    }

    return { barWidth: 0.65, height: 38, fontSize: 10, sideMargin: 6 };
  }

  ngOnChanges(): void {
    const svg = this.element.nativeElement;
    svg.replaceChildren();

    const validation = validateBarcodeForPrint(this.appBarcode, this.appBarcodeType);
    if (!validation.valid || !validation.format) {
      return;
    }

    const { barWidth, height, fontSize, sideMargin } = this.resolveBarLayout(
      validation.format,
      validation.normalizedValue,
    );

    try {
      JsBarcode(svg, validation.normalizedValue, {
        format: validation.format,
        width: barWidth,
        height,
        displayValue: true,
        font: 'monospace',
        fontSize,
        textMargin: 1,
        marginTop: 2,
        marginBottom: 2,
        marginLeft: sideMargin,
        marginRight: sideMargin,
        lineColor: '#000000',
        background: '#ffffff',
      });

      svg.setAttribute('shape-rendering', 'crispEdges');
    } catch (error) {
      svg.replaceChildren();
      console.error('Không tạo được mã vạch:', error);
    }
  }
}