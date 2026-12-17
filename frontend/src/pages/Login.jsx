import { useState } from "react";
import { Alert, Button, Form, Input, Typography } from "antd";
import { Navigate, useNavigate, useSearchParams } from "react-router-dom";
import { useAuth } from "../auth.jsx";
import { errorMessage } from "../api.js";

export default function Login() {
  const { user, login } = useAuth();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(false);

  if (user) return <Navigate to="/" replace />;

  const onFinish = async (values) => {
    setError("");
    setLoading(true);
    try {
      await login(values.username, values.password);
      navigate("/", { replace: true });
    } catch (err) {
      setError(errorMessage(err));
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="hr-login">
      <div className="hr-login-brand">
        <div className="hr-brand" style={{ padding: 0 }}>
          <span className="hr-logo"><img src="/logo.png" alt="" /></span>
          <div><b>VNPT Kiến An</b><small>Hải Phòng</small></div>
        </div>
        <div>
          <h1>Quản lý nhân sự và nghỉ phép</h1>
          <p>Gửi đơn nghỉ, phê duyệt theo từng cấp và theo dõi chấm công trên một hệ thống thống nhất.</p>
          <ul>
            <li>Gửi đơn và theo dõi trạng thái xử lý</li>
            <li>Phê duyệt nhiều cấp, có thông báo</li>
            <li>Chấm công và báo cáo theo tháng</li>
          </ul>
        </div>
        <small style={{ color: "rgba(255,255,255,0.5)" }}>Đồ án thực tập tốt nghiệp</small>
      </div>
      <div className="hr-login-form">
        <div className="hr-login-card">
          <Typography.Title level={3} style={{ marginBottom: 4 }}>Đăng nhập</Typography.Title>
          <Typography.Paragraph type="secondary">Dùng tài khoản do quản trị viên cấp.</Typography.Paragraph>

          {params.get("expired") && !error && (
            <Alert type="warning" showIcon style={{ marginBottom: 16 }}
              message="Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại" />
          )}
          {error && <Alert type="error" showIcon style={{ marginBottom: 16 }} message={error} />}

          <Form layout="vertical" onFinish={onFinish} autoComplete="off" size="large">
            <Form.Item label="Tên đăng nhập" name="username"
              rules={[{ required: true, message: "Vui lòng nhập tên đăng nhập" }]}>
              <Input maxLength={50} placeholder="Nhập tên đăng nhập" />
            </Form.Item>
            <Form.Item label="Mật khẩu" name="password"
              rules={[{ required: true, message: "Vui lòng nhập mật khẩu" }]}>
              <Input.Password placeholder="Nhập mật khẩu" />
            </Form.Item>
            <Button type="primary" htmlType="submit" block loading={loading}>Đăng nhập</Button>
          </Form>

          <Typography.Paragraph type="secondary" style={{ marginTop: 16, marginBottom: 0 }}>
            Quên mật khẩu? Vui lòng liên hệ quản trị để được cấp lại mật khẩu.
          </Typography.Paragraph>
        </div>
      </div>
    </div>
  );
}
