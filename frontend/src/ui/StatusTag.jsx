import { Tag } from 'antd'

// Nhãn trạng thái đơn nghỉ có màu: <StatusTag status="Đã duyệt" />
const pick = (s = '') => {
  const t = String(s).toLowerCase()
  if (t.includes('chờ') || t.includes('pending')) return 'gold'
  if (t.includes('đã duyệt') || t.includes('approved')) return 'green'
  if (t.includes('từ chối') || t.includes('rejected')) return 'red'
  if (t.includes('hủy') || t.includes('cancel')) return 'default'
  return 'blue'
}

export default function StatusTag({ status }) {
  return <Tag color={pick(status)} style={{ marginInlineEnd: 0 }}>{status}</Tag>
}
