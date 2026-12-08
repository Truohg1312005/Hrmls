import { useState } from "react";
import { Alert, Button, Card, Form, Input, Typography } from "antd";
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
<div style={{
  minHeight: '100vh', display: 'flex',
  alignItems: 'center', justifyContent: 'center',
  background: 'linear-gradient(135deg, #0067b8 0%, #00a3e0 100%)',
}}>
      <Card style={{ width: 400 }}>
<div style={{ textAlign: 'center' }}>
  <img src="/logo.png" alt="logo" style={{ width: 72, marginBottom: 12 }} />
  <Typography.Title level={3} style={{ marginBottom: 4 }}>
    Hệ thống quản lý nhân sự và nghỉ phép
  </Typography.Title>
  <Typography.Paragraph type="secondary">
    VNPT Kiến An, Hải Phòng
  </Typography.Paragraph>
</div>

        {params.get("expired") && !error && (
          <Alert type="warning" showIcon style={{ marginBottom: 16 }}
            message="Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại" />
        )}
        {error && <Alert type="error" showIcon style={{ marginBottom: 16 }} message={error} />}

        <Form layout="vertical" onFinish={onFinish} autoComplete="off">
          <Form.Item label="Tên đăng nhập" name="username"
            rules={[{ required: true, message: "Vui lòng nhập tên đăng nhập" }]}>
            <Input maxLength={50} placeholder="Nhập tên đăng nhập" />
          </Form.Item>
          <Form.Item label="Mật khẩu" name="password"
            rules={[{ required: true, message: "Vui lòng nhập mật khẩu" }]}>
            <Input.Password placeholder="Nhập mật khẩu" />
          </Form.Item>
          <Button type="primary" htmlType="submit" block loading={loading}>
            Đăng nhập
          </Button>
        </Form>

        <Typography.Paragraph type="secondary" style={{ marginTop: 16, marginBottom: 0, textAlign: "center" }}>
          Quên mật khẩu? Vui lòng liên hệ quản trị để được cấp lại mật khẩu.
        </Typography.Paragraph>
      </Card>
    </div>
  );
}
