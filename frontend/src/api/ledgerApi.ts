import axios, { AxiosInstance } from 'axios';

export type AccountType = 'Asset' | 'Liability' | 'Equity' | 'Revenue' | 'Expense';
export type AccountStatus = 'Active' | 'Suspended' | 'Closed';

export interface Account {
  id: number;
  accountNumber: string;
  name: string;
  description?: string;
  type: AccountType;
  category: string;
  normalBalance: 'Debit' | 'Credit';
  currency: string;
  status: AccountStatus;
  balance: number;
  createdAt: string;
}

export interface CreateAccountDto {
  accountNumber: string;
  name: string;
  description?: string;
  type: AccountType;
  category: string;
  currency: string;
  openingBalance: number;
}

export interface Payment {
  id: number;
  reference: string;
  sourceAccountId: number;
  destinationAccountId: number;
  amount: number;
  currency: string;
  description: string;
  status: 'Initiated' | 'Validated' | 'Posted' | 'Failed' | 'Reversed';
  ledgerTransactionId?: number;
  journalEntryId?: number;
  createdAt: string;
  postedAt?: string;
  idempotentReplay?: boolean;
}

export type Transaction = Payment;

export interface TransferRequestDto {
  sourceAccountId: number;
  destinationAccountId: number;
  amount: number;
  currency: string;
  description: string;
}

export interface LoginDto { email: string; password: string; }
export interface RegisterDto { fullName: string; email: string; password: string; }
export interface AuthResponse {
  accessToken: string;
  userId: string;
  email: string;
  fullName: string;
  roles: string[];
  expiresAt: string;
}

export interface DashboardSummary {
  totalAssets: number;
  totalLiabilities: number;
  totalEquity: number;
  totalRevenue: number;
  totalExpenses: number;
  transactionCount: number;
  recentTransactions: Payment[];
}

const TOKEN_KEY = 'ledger_token';

function createClient(): AxiosInstance {
  const client = axios.create({
    baseURL: '/api',
    timeout: 15_000,
    headers: { 'Content-Type': 'application/json' },
  });
  client.interceptors.request.use((config) => {
    const token = localStorage.getItem(TOKEN_KEY);
    if (token) config.headers.Authorization = `Bearer ${token}`;
    return config;
  });
  client.interceptors.response.use(
    response => response,
    error => {
      if (error.response?.status === 401) {
        localStorage.removeItem(TOKEN_KEY);
        window.location.href = '/login';
      }
      return Promise.reject(error);
    });
  return client;
}

const api = createClient();

export const authApi = {
  login: (data: LoginDto) => api.post<AuthResponse>('/auth/login', data).then(response => response.data),
  register: (data: RegisterDto) => api.post('/auth/register', data).then(response => response.data),
  me: async () => {
    const response = await api.get('/auth/me');
    return {
      ...response.data,
      accessToken: localStorage.getItem(TOKEN_KEY) ?? '',
      expiresAt: '',
    } as AuthResponse;
  },
  saveToken: (token: string) => localStorage.setItem(TOKEN_KEY, token),
  getToken: () => localStorage.getItem(TOKEN_KEY),
  clearToken: () => localStorage.removeItem(TOKEN_KEY),
  isLoggedIn: () => Boolean(localStorage.getItem(TOKEN_KEY)),
};

export const accountsApi = {
  list: () => api.get<Account[]>('/accounts').then(response => response.data),
  get: (id: number) => api.get<Account>(`/accounts/${id}`).then(response => response.data),
  balance: (id: number) => api.get(`/accounts/${id}/balance`).then(response => response.data),
  create: (data: CreateAccountDto) => api.post<Account>('/accounts', data).then(response => response.data),
};

export const paymentsApi = {
  list: (params?: { page?: number; pageSize?: number }) => api.get<Payment[]>('/payments', { params }).then(response => response.data),
  get: (id: number) => api.get<Payment>(`/payments/${id}`).then(response => response.data),
  transfer: (data: TransferRequestDto) => api.post<Payment>('/payments/transfer', data, {
    headers: { 'Idempotency-Key': crypto.randomUUID() },
  }).then(response => response.data),
};

export const transactionsApi = {
  list: (params?: { page?: number; pageSize?: number }) => paymentsApi.list(params),
  get: (id: number) => paymentsApi.get(id),
  create: (data: TransferRequestDto) => paymentsApi.transfer(data),
};

export const dashboardApi = {
  summary: async (): Promise<DashboardSummary> => {
    const [accounts, recentTransactions] = await Promise.all([
      accountsApi.list(),
      paymentsApi.list({ page: 1, pageSize: 8 }),
    ]);
    const total = (type: AccountType) => accounts
      .filter(account => account.type === type)
      .reduce((sum, account) => sum + account.balance, 0);
    return {
      totalAssets: total('Asset'),
      totalLiabilities: total('Liability'),
      totalEquity: total('Equity'),
      totalRevenue: total('Revenue'),
      totalExpenses: total('Expense'),
      transactionCount: recentTransactions.length,
      recentTransactions,
    };
  },
};
