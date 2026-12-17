import { useEffect, useState } from "react";
import { Avatar, Badge, Button, Dropdown, Layout, Menu, Tooltip } from "antd";
import { BellOutlined, LockOutlined, LogoutOutlined, MenuFoldOutlined, MenuUnfoldOutlined, UserOutlined } from "@ant-design/icons";
import { Outlet, useLocation, useNavigate } from "react-router-dom";
import { useAuth } from "../auth.jsx";
import { api } from "../api.js";
import { MENU, ROLE_LABEL } from "../menu.jsx";

const { Header, Sider, Content } = Layout;

// Nhóm menu cho dễ tìm; mục nào chưa có trong nhóm sẽ rơi vào nhóm "Khác"
const GROUPS = [
  { title: "Cá nhân", paths: ["/", "/tao-don", "/don-cua-toi", "/cham-cong-cua-toi", "/ho-so-ca-nhan", "/lich-nghi", "/thong-bao", "/doi-mat-khau"] },
  { title: "Quản lý", paths: ["/don-cho-duyet", "/tong-hop-cong", "/bao-cao", "/nhan-vien"] },
  { title: "Quản trị", paths: ["/tai-khoan", "/phong-ban", "/loai-nghi", "/ngay-le", "/cau-hinh-duyet", "/cham-cong"] },
];

export default function MainLayout() {
  const { user, logout } = useAuth();
  const navigate = useNavigate();
  const location = useLocation();
  const locked = user.mustChangePassword; // đang buộc đổi mật khẩu: ẩn menu
  const [collapsed, setCollapsed] = useState(false);
  const [unread, setUnread] = useState(0);

  useEffect(() => {
    if (locked) return undefined;
    let stop = false;
    const load = () => api.get("/api/notifications/unread-count").then((r) => { if (!stop) setUnread(r.data.count); }).catch(() => {});
    load();
    const t = setInterval(load, 60000);
    return () => { stop = true; clearInterval(t); };
  }, [locked, location.pathname]);

  const visible = MENU.filter((m) => m.roles.includes(user.role));
  const toItem = (m) => ({ key: m.path, icon: m.icon, label: m.label });
  const used = new Set();
  const items = GROUPS.map((g) => {
    const children = visible.filter((m) => g.paths.includes(m.path));
    children.forEach((m) => used.add(m.path));
    return children.length ? { type: "group", key: `g-${g.title}`, label: g.title, children: children.map(toItem) } : null;
  }).filter(Boolean);
  const rest = visible.filter((m) => !used.has(m.path));
  if (rest.length) items.push({ type: "group", key: "g-other", label: "Khác", children: rest.map(toItem) });

  const path = location.pathname;
  const current = MENU.find((m) => m.path === path);
  const title = current?.label ?? (path.startsWith("/don/") ? "Chi tiết đơn nghỉ" : "");
  const group = GROUPS.find((g) => g.paths.includes(path) || (path.startsWith("/don/") && g.title === "Cá nhân"))?.title;
  const selected = path.startsWith("/don/") ? "/don-cua-toi" : path;

  const initial = (user.fullName ?? "U").trim().split(/\s+/).slice(-1)[0]?.[0] ?? "U";
  const doLogout = () => {
    logout();
    navigate("/login", { replace: true });
  };
  const userMenu = [
    ...(locked ? [] : [{ key: "/ho-so-ca-nhan", icon: <UserOutlined />, label: "Hồ sơ cá nhân" }]),
    { key: "/doi-mat-khau", icon: <LockOutlined />, label: "Đổi mật khẩu" },
    { type: "divider" },
    { key: "logout", icon: <LogoutOutlined />, label: "Đăng xuất", danger: true, onClick: doLogout },
  ];
  const onUserMenu = ({ key }) => {
    if (key !== "logout") navigate(key);
  };

  return (
    <Layout style={{ minHeight: "100vh" }}>
      {!locked && (
        <Sider className="hr-sider" width={264} theme="dark" breakpoint="lg" collapsedWidth={0} trigger={null}
          collapsed={collapsed} onBreakpoint={setCollapsed}>
          <div className="hr-brand">
            <span className="hr-logo"><img src="/logo.png" alt="" /></span>
            <div><b>VNPT Kiến An</b><small>Nhân sự và nghỉ phép</small></div>
          </div>
          <Menu theme="dark" mode="inline" selectedKeys={[selected]} items={items} onClick={({ key }) => navigate(key)} />
        </Sider>
      )}
      <Layout>
        <Header className="hr-header">
          <div style={{ display: "flex", alignItems: "center", gap: 12 }}>
            {!locked && (
              <Button type="text" aria-label="Thu gọn menu" icon={collapsed ? <MenuUnfoldOutlined /> : <MenuFoldOutlined />}
                onClick={() => setCollapsed(!collapsed)} />
            )}
            <div className="hr-crumb">
              {group && <span>{group}</span>}
              <h1 className="hr-title">{title || "Hệ thống quản lý nhân sự và nghỉ phép"}</h1>
            </div>
          </div>
          <div style={{ display: "flex", alignItems: "center", gap: 12 }}>
            {!locked && (
              <Badge count={unread} size="small" overflowCount={99}>
                <Button type="text" shape="circle" aria-label="Thông báo" icon={<BellOutlined style={{ fontSize: 18 }} />}
                  onClick={() => navigate("/thong-bao")} />
              </Badge>
            )}
            <Dropdown menu={{ items: userMenu, onClick: onUserMenu }} trigger={["click"]} placement="bottomRight">
              <div className="hr-user" role="button" tabIndex={0}>
                <Avatar style={{ background: "#0067b8" }}>{initial}</Avatar>
                <div style={{ lineHeight: 1.3 }}>
                  <div style={{ fontWeight: 500 }}>{user.fullName}</div>
                  <small>{ROLE_LABEL[user.role] ?? user.role}</small>
                </div>
              </div>
            </Dropdown>
            <Tooltip title="Đăng xuất">
              <Button type="text" shape="circle" aria-label="Đăng xuất" icon={<LogoutOutlined style={{ fontSize: 18 }} />} onClick={doLogout} />
            </Tooltip>
          </div>
        </Header>
        <Content className="hr-content">
          <Outlet />
        </Content>
      </Layout>
    </Layout>
  );
}
