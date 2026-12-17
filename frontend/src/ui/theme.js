// Bộ màu và kiểu chữ dùng chung cho toàn trang (Ant Design 5)
export const theme = {
  token: {
    colorPrimary: '#0067b8',
    colorInfo: '#0067b8',
    borderRadius: 8,
    fontSize: 14,
    fontFamily: "'Be Vietnam Pro', 'Segoe UI', system-ui, sans-serif",
    colorBgLayout: '#f3f5f9',
    colorTextHeading: '#0b1f3a',
    colorBorderSecondary: '#e5e9f0',
  },
  components: {
    Layout: { siderBg: '#0b1f3a', headerBg: '#ffffff', headerHeight: 64, headerPadding: '0 24px', bodyBg: '#f3f5f9' },
    Menu: {
      darkItemBg: 'transparent',
      darkItemColor: 'rgba(255,255,255,0.72)',
      darkItemHoverBg: 'rgba(255,255,255,0.08)',
      darkItemHoverColor: '#ffffff',
      darkItemSelectedBg: '#0067b8',
      darkItemSelectedColor: '#ffffff',
      darkGroupTitleColor: 'rgba(255,255,255,0.45)',
      itemBorderRadius: 8,
      itemHeight: 40,
      itemMarginInline: 12,
    },
    Table: { headerBg: '#f7f9fc', headerColor: '#33415c', rowHoverBg: '#f5f9ff', borderColor: '#e5e9f0' },
    Card: { borderRadiusLG: 12, headerFontSize: 16 },
    Button: { fontWeight: 500 },
  },
}
