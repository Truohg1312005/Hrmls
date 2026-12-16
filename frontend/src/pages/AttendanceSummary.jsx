import { useCallback, useEffect, useState } from "react";
import { Card, DatePicker, Select, Space, Statistic, Table, Tag, message } from "antd";
import dayjs from "dayjs";
import { api, errorMessage } from "../api.js";

export default function AttendanceSummary() {
  const [month, setMonth] = useState(dayjs());
  const [dept, setDept] = useState();
  const [departments, setDepartments] = useState([]);
  const [data, setData] = useState({ standardDays: 0, items: [] });
  const [loading, setLoading] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const { data } = await api.get("/api/attendance-summary", {
        params: { year: month.year(), month: month.month() + 1, departmentId: dept },
      });
      setData(data);
    } catch (err) {
      message.error(errorMessage(err));
    } finally {
      setLoading(false);
    }
  }, [month, dept]);
  useEffect(() => { load(); }, [load]);
  useEffect(() => {
    api.get("/api/departments").then((r) => setDepartments(r.data)).catch(() => {});
  }, []);

  const columns = [
    { title: "Mã", dataIndex: "code", width: 90 },
    { title: "Họ và tên", dataIndex: "fullName" },
    { title: "Phòng ban", dataIndex: "department" },
    { title: "Ngày công", align: "center", render: (_, r) => `${r.workDays} / ${data.standardDays}` },
    { title: "Tổng giờ", dataIndex: "totalHours", align: "right" },
    { title: "Nghỉ phép (ngày)", dataIndex: "leaveDays", align: "right" },
    {
      title: "Thiếu giờ ra", dataIndex: "missingCheckOut", align: "center",
      render: (v) => (v > 0 ? <Tag color="red">{v} ngày</Tag> : <Tag>0</Tag>),
    },
  ];

  return (
    <Card
      title="Tổng hợp công tháng"
      extra={
        <Space wrap>
          <Select allowClear placeholder="Tất cả phòng ban" style={{ width: 200 }} value={dept} onChange={setDept}
            options={departments.map((d) => ({ value: d.id, label: d.name }))} />
          <DatePicker picker="month" allowClear={false} value={month} format="MM/YYYY" onChange={(v) => v && setMonth(v)} />
        </Space>
      }
    >
      <Space size={32} style={{ marginBottom: 16 }}>
        <Statistic title="Ngày làm việc chuẩn trong tháng" value={data.standardDays} />
        <Statistic title="Số nhân viên" value={data.items.length} />
      </Space>
      <Table rowKey="id" size="middle" loading={loading} dataSource={data.items} columns={columns}
        pagination={{ pageSize: 15, hideOnSinglePage: true }} scroll={{ x: "max-content" }}
        locale={{ emptyText: "Không có nhân viên trong phạm vi này" }} />
      <p style={{ color: "#667085", marginTop: 12, marginBottom: 0 }}>
        Ngày công là số ngày có đủ giờ vào và giờ ra. Nghỉ phép tính theo đơn đã duyệt có ngày bắt đầu trong tháng.
      </p>
    </Card>
  );
}
