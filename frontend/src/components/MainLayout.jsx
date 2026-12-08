import { Button, Layout, Menu, Space, Tag, Typography } from "antd";
import { LogoutOutlined } from "@ant-design/icons";
import { Outlet, useLocation, useNavigate } from "react-router-dom";
import { useAuth } from "../auth.jsx";
import { MENU, ROLE_LABEL } from "../menu.jsx";

const { Header, Sider, Content } = Layout;

export default function MainLayout() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const locked = user.mustChangePassword; // đang buộc đổi mật khẩu: ẩn menu

  const items = MENU.filter((m) => m.roles.includes(user.role)).map((m) => ({
    key: m.path,
    icon: m.icon,
    label: m.label,
  }));

  const onLogout = () => {
    logout();
    navigate("/login");
  };

  return (
    <Layout style={{ minHeight: "100vh" }}>
      {!locked && (
        <Sider width={250} theme="light" breakpoint="lg" collapsedWidth={0}>
          <div style={{ color: '#fff', padding: 16, fontWeight: 700, display: 'flex', alignItems: 'center', gap: 8 }}>
  <img src="/logo.png" alt="logo" style={{ height: 32 }} />
  VNPT Kiến An
</div>
          <Menu
            mode="inline"
            selectedKeys={[location.pathname]}
            items={items}
            onClick={({ key }) => navigate(key)}
          />
        </Sider>
      )}
      <Layout>
        <Header
          style={{
            background: "#fff", display: "flex", justifyContent: "space-between",
            alignItems: "center", padding: "0 24px", borderBottom: "1px solid #f0f0f0",
          }}
        >
          <Typography.Text strong>Hệ thống quản lý nhân sự và nghỉ phép</Typography.Text>
          <Space>
            <Typography.Text>{user.fullName}</Typography.Text>
            <Tag color="blue">{ROLE_LABEL[user.role] ?? user.role}</Tag>
            <Button icon={<LogoutOutlined />} onClick={onLogout}>
              Đăng xuất
            </Button>
          </Space>
        </Header>
        <Content style={{ margin: 24 }}>
          <Outlet />
        </Content>
      </Layout>
    </Layout>
  );
}
