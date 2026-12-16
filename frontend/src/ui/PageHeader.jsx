// Tiêu đề trang thống nhất: <PageHeader title="Đơn của tôi" subtitle="..." extra={<Button>Tạo đơn</Button>} />
export default function PageHeader({ title, subtitle, extra }) {
  return (
    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-end', gap: 16, flexWrap: 'wrap', marginBottom: 20 }}>
      <div>
        <h1 style={{ margin: 0, fontSize: 22, fontWeight: 700 }}>{title}</h1>
        {subtitle && <div style={{ color: '#667085', marginTop: 2 }}>{subtitle}</div>}
      </div>
      {extra}
    </div>
  )
}
