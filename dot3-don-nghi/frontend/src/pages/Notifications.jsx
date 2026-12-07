import { useCallback, useEffect, useState } from "react";
import { Badge, Button, Card, List, Typography, message } from "antd";
import { useNavigate } from "react-router-dom";
import dayjs from "dayjs";
import { api, errorMessage } from "../api.js";

export default function Notifications() {
  const navigate = useNavigate();
  const [data, setData] = useState({ total: 0, items: [] });
  const [page, setPage] = useState(1);
  const [loading, setLoading] = useState(false);

  const load = useCallback(async () => {
    setLoading(true);
    try {
      const { data } = await api.get("/api/notifications", { params: { page, pageSize: 10 } });
      setData(data);
    } catch (err) {
      message.error(errorMessage(err));
    } finally {
      setLoading(false);
    }
  }, [page]);
  useEffect(() => { load(); }, [load]);

  const open = async (n) => {
    if (!n.isRead) await api.post(`/api/notifications/${n.id}/read`, {}).catch(() => {});
    if (n.requestId) navigate(`/don/${n.requestId}`);
    else load();
  };

  const readAll = async () => {
    try {
      await api.post("/api/notifications/read-all", {});
      load();
    } catch (err) {
      message.error(errorMessage(err));
    }
  };

  return (
    <Card title="Thông báo" extra={<Button onClick={readAll}>Đánh dấu tất cả đã đọc</Button>}>
      <List loading={loading} dataSource={data.items} locale={{ emptyText: "Bạn chưa có thông báo nào" }}
        pagination={{ current: page, pageSize: 10, total: data.total, showSizeChanger: false, hideOnSinglePage: true, onChange: setPage }}
        renderItem={(n) => (
          <List.Item style={{ cursor: "pointer" }} onClick={() => open(n)}>
            <List.Item.Meta
              avatar={<Badge dot={!n.isRead} />}
              title={<Typography.Text strong={!n.isRead}>{n.content}</Typography.Text>}
              description={dayjs(n.createdAt).format("DD/MM/YYYY HH:mm")}
            />
          </List.Item>
        )} />
    </Card>
  );
}
