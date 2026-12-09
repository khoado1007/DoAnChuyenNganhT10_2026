import React from 'react';
import ReactDOM from 'react-dom/client';
import { App as AntApp, ConfigProvider } from 'antd';
import viVN from 'antd/locale/vi_VN';
import '@fontsource/be-vietnam-pro/400.css';
import '@fontsource/be-vietnam-pro/500.css';
import '@fontsource/be-vietnam-pro/600.css';
import '@fontsource/be-vietnam-pro/700.css';
import App from './App';
import DemoBanner from './demo/DemoBanner';
import { isDemoMode } from './demo/mode';
import PageBoundary from './PageBoundary';
import './styles.css';

// Gắn class toàn cục khi ở chế độ demo để bù trừ chiều cao cho thanh `DemoBanner`.
if (isDemoMode) {
  document.body.classList.add('demo-mode');
}

/** Khởi tạo ứng dụng React với locale tiếng Việt và hệ token giao diện nhất quán của IT Desk. */
ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <ConfigProvider
      locale={viVN}
      theme={{
        token: {
          colorPrimary: '#0047AB',
          colorInfo: '#0369A1',
          colorSuccess: '#15803D',
          colorWarning: '#B45309',
          colorError: '#B91C1C',
          colorText: '#0F172A',
          colorTextSecondary: '#475569',
          colorTextTertiary: '#64748B',
          colorBorder: '#CBD5E1',
          colorBorderSecondary: '#E2E8F0',
          colorBgLayout: '#F4F6F9',
          colorBgContainer: '#FFFFFF',
          colorBgElevated: '#FFFFFF',
          borderRadius: 8,
          borderRadiusLG: 12,
          controlHeight: 38,
          fontFamily: '"Be Vietnam Pro", "Segoe UI", system-ui, -apple-system, sans-serif',
          fontSize: 14,
        },
        components: {
          Button: {
            primaryShadow: 'none',
            defaultShadow: 'none',
            fontWeight: 500,
          },
          Card: {
            borderRadiusLG: 12,
            headerBg: 'transparent',
            headerFontSize: 15,
          },
          Table: {
            headerBg: '#F8FAFC',
            headerColor: '#475569',
            rowHoverBg: '#F8FAFC',
            borderColor: '#EEF2F6',
            headerSplitColor: 'transparent',
          },
          Menu: {
            itemSelectedBg: '#EFF6FF',
            itemSelectedColor: '#0047AB',
          },
          Modal: {
            borderRadiusLG: 12,
          },
          Tabs: {
            itemColor: '#475569',
            itemSelectedColor: '#0047AB',
            inkBarColor: '#0047AB',
          },
          Tag: {
            borderRadiusSM: 6,
          },
        },
      }}
    >
      <AntApp>
        <DemoBanner />
        <PageBoundary>
          <App />
        </PageBoundary>
      </AntApp>
    </ConfigProvider>
  </React.StrictMode>,
);
