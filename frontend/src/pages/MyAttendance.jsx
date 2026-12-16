import { useCallback, useEffect, useState } from "react";
import { Alert, Button, Card, DatePicker, Space, Statistic, Table, Typography, message } from "antd";
import { LoginOutlined, LogoutOutlined } from "@ant-design/icons";
import dayjs from "dayjs";
import { api, errorMessage } from "../api.js";

const hm = (v) => (v ? String(v).slice(0, 5) : "—");

export default function MyAttendance() {
  const [today, setToday] = useState(null);
  const [month, setMonth] = useState(dayjs());
  const [list, setList] = useState({ items: [], totalHours: 0, days: 0 });
  const [busy, setBusy] = useState(false);
  const [clock, setClock] = useState(dayjs());

  useEffect(() => {
    const t = setInterval(() => setClock(dayjs()), 1000);
    return () => clearInterval(t);
  }, []);

  const load = useCallback(async () => {
    try {
      const [t, m] = await Promise.all([
        api.get("/api/my-attendance/today"),
        api.get("/api/my-attendance/month", { params: { year: month.year(), month: month.month() + 1 } }),
      ]);
      setToday(t.data.attendance);
      setList(m.data);
    } catch (err) {
      message.error(errorMessage(err));
    }
  }, [month]);
  useEffect(() => { load(); }, [load]);

  const act = async (path) => {
    setBusy(true);
    try {
      const { data } = await api.post(`/api/my-attendance/${path}`);
      message.success(data.message);
      await load();
    } catch (err) {
      message.error(errorMessage(err));
    } finally {
      setBusy(false);
    }
  };

  const checkedIn = !!today?.checkIn;
  const checkedOut = !!today?.checkOut;
  const status = !checkedIn
    ? { type: "info", text: "Bạn chưa vào ca hôm nay." }
    : !checkedOut
      ? { type: "success", text: `Bạn đã vào ca lúc ${hm(today.checkIn)}. Nhớ bấm Ra ca khi kết thúc.` }
      : { type: "success", text: `Hôm nay bạn làm từ ${hm(today.checkIn)} đến ${hm(today.checkOut)} (${today.hours} giờ).` };

  const columns = [
    { title: "Ngày", dataIndex: "workDate", render: (v) => dayjs(v).format("DD/MM/YYYY") },
    { title: "Vào ca", dataIndex: "checkIn", render: hm },
    { title: "Ra ca", dataIndex: "checkOut", render: hm },
    { title: "Số giờ", dataIndex: "hours", align: "right" },
    { title: "Ghi chú", dataIndex: "note", render: (v) => v ?? "" },
  ];

  return (
    <Space direction="vertical" size={16} style={{ width: "100%" }}>
      <Card title="Chấm công hôm nay">
        <Typography.Title level={1} style={{ margin: 0, fontVariantNumeric: "tabular-nums" }}>
          {clock.format("HH:mm:ss")}
        </Typography.Title>
        <Typography.Paragraph type="secondary">{clock.format("DD/MM/YYYY")}. Giờ ghi nhận do hệ thống tự lấy khi bạn bấm nút.</Typography.Paragraph>
        <Alert type={status.type} showIcon message={status.text} style={{ marginBottom: 16 }} />
        <Space>
          <Button type="primary" size="large" icon={<LoginOutlined />} loading={busy} disabled={checkedIn} onClick={() => act("check-in")}>
            Vào ca
          </Button>
          <Button size="large" icon={<LogoutOutlined />} loading={busy} disabled={!checkedIn || checkedOut} onClick={() => act("check-out")}>
            Ra ca
          </Button>
        </Space>
      </Card>
      <Card
        title="Lịch sử chấm công"
        extra={<DatePicker picker="month" allowClear={false} value={month} format="MM/YYYY" onChange={(v) => v && setMonth(v)} />}
      >
        <Space size={32} style={{ marginBottom: 16 }}>
          <Statistic title="Số ngày có công" value={list.days} />
          <Statistic title="Tổng số giờ" value={list.totalHours} precision={1} />
        </Space>
        <Table rowKey="workDate" size="middle" dataSource={list.items} columns={columns} pagination={false}
          scroll={{ x: "max-content" }} locale={{ emptyText: "Chưa có dữ liệu chấm công trong tháng này" }} />
      </Card>
    </Space>
  );
}
