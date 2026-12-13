
export interface DailyRevenueDto {
  date: string;
  completedSaleCount: number;
  revenue: number;
}

export interface RevenueReportDto {
  storeCode: string;
  currencyCode: string;
  timeZoneId: string;
  fromDate: string;
  toDate: string;
  completedSaleCount: number;
  totalRevenue: number;
  averageSaleValue: number;
dailyRevenues: DailyRevenueDto[];
}

export interface ShiftRevenueDto {
  cashierShiftId: number;
  shiftNumber: string;
  registerCode: string;
  shiftStatus: string;
  completedSaleCount: number;
  totalRevenue: number;
}

export interface PaymentMethodRevenueDto {
  paymentMethod: string;
  confirmedPaymentCount: number;
  confirmedAmount: number;
}

export interface RevenueBreakdownReportDto {
  storeCode: string;
  currencyCode: string;
  timeZoneId: string;
  fromDate: string;
  toDate: string;
  completedSaleCount: number;
  totalRevenue: number;
  confirmedPaymentAmount: number;
  shiftRevenues: ShiftRevenueDto[];
  paymentMethods: PaymentMethodRevenueDto[];
}
