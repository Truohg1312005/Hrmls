import { useCallback, useEffect, useState } from "react";
import { Alert, Button, Card, Col, List, Progress, Row, Space, Statistic, Tag, message } from "antd";
import {
  BellOutlined, CheckCircleOutlined, CheckSquareOutlined, ClockCircleOutlined, FormOutlined,
  LoginOutlined, LogoutOutlined, SafetyCertificateOutlined,
} from "@ant-design/icons";
import { Link, useNavigate } from "react-router-dom";
import dayjs from "dayjs";
import { useAuth } from "../auth.jsx";
import { api, errorMessage } from "../api.js";
import { REQ_STATUS, formatRange } from "../labels.js";

const hm = (v) => (v ? String(v).slice(0, 5) : "—");
const ok = (r) => (r.status === "fulfilled" ? r.value.data : null);

function Stat({ icon, title, value, suffix }) {
  return (
    <Card className="hr-stat">
      <div className="hr-stat-icon">{icon}</div>
      <Statistic title={title} value={value ?? "—"} suffix={value != null ? suffix : undefined} />
    </Card>
  );
}

export default function Home() {
  const { user } = useAuth();
  const navigate = useNavigate();
  const isMgr = user.role !== "EMPLOYEE";
  const [profile, setProfile] = useState(null);
  const [mine, setMine] = useState(null);
  const [unread, setUnread] = useState(null);
  const [waiting, setWaiting] = useState(null);
  const [today, setToday] = useState(null);
  const [busy, setBusy] = useState(false);

  const loadToday = useCallback(async () => {
    try {
      const { data } = await api.get("/api/my-attendance/today");
      setToday(data.attendance ?? {});
    } catch { setToday({}); }
  }, []);

  useEffect(() => {
    Promise.allSettled([
      api.get(`/api/employees/${user.employeeId}/profile`),
      api.get("/api/leave-requests/mine", { params: { pageSize: 100 } }),
      api.get("/api/notifications/unread-count"),
      isMgr ? api.get("/api/leave-requests/pending", { params: { pageSize: 1 } }) : Promise.resolve({ data: null }),
    ]).then(([p, m, n, q]) => {
      setProfile(ok(p)); setMine(ok(m)); setUnread(ok(n)?.count ?? null); setWaiting(ok(q)?.total ?? null);
    });
    loadToday();
  }, [user.employeeId, isMgr, loadToday]);

  const act = async (path) => {
    setBusy(true);
    try {
      const { data } = await api.post(`/api/my-attendance/${path}`);
      message.success(data.message);
      await loadToday();
    } catch (err) {
      message.error(errorMessage(err));
    } finally {
      setBusy(false);
    }
  };

  const items = mine?.items ?? [];
  const pending = items.filter((r) => r.status.startsWith("PENDING")).length;
  const approved = items.filter((r) => r.status === "APPROVED").length;
  const balances = profile?.balances ?? [];
  const annual = balances.find((b) => /phép năm/i.test(b.leaveTypeName)) ?? null;
  const remaining = annual ? annual.remaining : balances.length ? balances.reduce((s, b) => s + b.remaining, 0) : null;

  const checkedIn = !!today?.checkIn;
  const checkedOut = !!today?.checkOut;
  const clockText = !checkedIn ? "Bạn chưa vào ca hôm nay"
    : !checkedOut ? `Đã vào ca lúc ${hm(today.checkIn)}`
      : `Hôm nay: ${hm(today.checkIn)} – ${hm(today.checkOut)} (${today.hours} giờ)`;

  return (
    <Space direction="vertical" size={16} style={{ width: "100%" }}>
      <div className="hr-hero">
        <div>
          <h2>Xin chào, {user.fullName}</h2>
          <p>{[profile?.employee?.positionName, profile?.employee?.departmentName].filter(Boolean).join(" · ") || "VNPT Kiến An, Hải Phòng"}</p>
        </div>
        <Space wrap>
          <span className="date">{dayjs().format("DD/MM/YYYY")}</span>
          <Button type="primary" icon={<FormOutlined />} onClick={() => navigate("/tao-don")}>Tạo đơn nghỉ</Button>
        </Space>
      </div>

      <Row gutter={[16, 16]}>
        <Col xs={24} sm={12} xl={6}><Stat icon={<SafetyCertificateOutlined />} title={annual ? `${annual.leaveTypeName} còn lại` : "Số phép còn lại"} value={remaining} suffix="ngày" /></Col>
        <Col xs={24} sm={12} xl={6}><Stat icon={<ClockCircleOutlined />} title="Đơn của tôi đang chờ duyệt" value={mine ? pending : null} /></Col>
        <Col xs={24} sm={12} xl={6}>
          {isMgr
            ? <Stat icon={<CheckSquareOutlined />} title="Đơn chờ tôi duyệt" value={waiting} />
            : <Stat icon={<CheckCircleOutlined />} title="Đơn đã được duyệt" value={mine ? approved : null} />}
        </Col>
        <Col xs={24} sm={12} xl={6}><Stat icon={<BellOutlined />} title="Thông báo chưa đọc" value={unread} /></Col>
      </Row>

      <Row gutter={[16, 16]}>
        <Col xs={24} lg={14}>
          <Card title="Đơn nghỉ gần đây" extra={<Link to="/don-cua-toi">Xem tất cả</Link>}>
            <List
              dataSource={items.slice(0, 5)}
              locale={{ emptyText: "Bạn chưa có đơn nghỉ nào" }}
              renderItem={(r) => (
                <List.Item actions={[<Tag key="s" color={REQ_STATUS[r.status]?.color}>{REQ_STATUS[r.status]?.text ?? r.status}</Tag>]}>
                  <List.Item.Meta
                    title={<Link to={`/don/${r.id}`}>{r.code} · {r.leaveTypeName}</Link>}
                    description={`${formatRange(r.fromDate, r.toDate, r.session)} · ${r.days} ngày`}
                  />
                </List.Item>
              )}
            />
          </Card>
        </Col>
        <Col xs={24} lg={10}>
          <Space direction="vertical" size={16} style={{ width: "100%" }}>
            <Card title="Chấm công hôm nay">
              <div className="hr-clock">{dayjs().format("DD/MM/YYYY")}</div>
              <Alert style={{ margin: "12px 0" }} type={checkedIn ? "success" : "info"} showIcon message={clockText} />
              <Space>
                <Button type="primary" icon={<LoginOutlined />} loading={busy} disabled={checkedIn || today === null} onClick={() => act("check-in")}>Vào ca</Button>
                <Button icon={<LogoutOutlined />} loading={busy} disabled={!checkedIn || checkedOut} onClick={() => act("check-out")}>Ra ca</Button>
              </Space>
            </Card>
            <Card title={`Số phép năm ${profile?.year ?? dayjs().year()}`}>
              {balances.length === 0 && <span style={{ color: "#5b667a" }}>Chưa có số phép</span>}
              {balances.map((b) => (
                <div key={b.id} style={{ marginBottom: 12 }}>
                  <div style={{ display: "flex", justifyContent: "space-between" }}>
                    <span>{b.leaveTypeName}</span>
                    <span style={{ color: "#5b667a" }}>còn {b.remaining} / {b.total} ngày</span>
                  </div>
                  <Progress percent={b.total ? Math.round(((b.used + b.held) / b.total) * 100) : 0} showInfo={false} />
                </div>
              ))}
            </Card>
          </Space>
        </Col>
      </Row>
    </Space>
  );
}
