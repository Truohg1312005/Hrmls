import { Alert, Card, Typography } from "antd";
import { useAuth } from "../auth.jsx";
import { ROLE_LABEL } from "../menu.jsx";

export default function Home() {
  const { user } = useAuth();
  return (
    <Card>
      <Typography.Title level={3}>
  Chào mừng đến với hệ thống quản lý nhân sự VNPT Kiến An
</Typography.Title>
      <Typography.Paragraph>
        Bạn đang đăng nhập với vai trò <b>{ROLE_LABEL[user.role] ?? user.role}</b>.
      </Typography.Paragraph>
      <Alert
        type="success"
        showIcon
        message="Khung dự án đã chạy"
        description="Đăng nhập, phân quyền theo vai trò và đổi mật khẩu đã hoạt động. Các chức năng khác trong menu sẽ được bổ sung theo từng bước."
      />
    </Card>
  );
}
