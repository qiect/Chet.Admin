<script lang="ts" setup>
import type { VbenFormSchema } from '@vben/common-ui';
import type { SliderCaptchaActionType } from '@vben/common-ui';

import { computed, onMounted, reactive, ref } from 'vue';

import { useVbenForm, VbenButton, z, SliderCaptcha } from '@vben/common-ui';
import { $t } from '@vben/locales';

import { getCaptchaApi } from '#/api';
import { useAuthStore } from '#/store';

defineOptions({ name: 'Login' });

const authStore = useAuthStore();

// 滑块验证状态
const captchaVerified = ref(false);
const sliderRef = ref<SliderCaptchaActionType>();
const lockMessage = ref('');

// 图形验证码（后端校验）
const captchaId = ref('');
const captchaSvg = ref('');
const captchaCode = ref('');
const captchaLoading = ref(false);

async function loadCaptcha() {
  captchaLoading.value = true;
  try {
    const res = await getCaptchaApi();
    captchaId.value = res?.id ?? '';
    captchaSvg.value = res?.svg ?? '';
  } catch {
    captchaSvg.value = '';
  } finally {
    captchaLoading.value = false;
  }
}

onMounted(() => {
  loadCaptcha();
});

const formSchema = computed((): VbenFormSchema[] => {
  return [
    {
      component: 'VbenInput',
      componentProps: {
        placeholder: $t('authentication.emailTip'),
      },
      defaultValue: 'admin@example.com',
      fieldName: 'email',
      label: $t('authentication.email'),
      rules: z
        .string()
        .min(1, { message: $t('authentication.emailTip') })
        .email({ message: $t('authentication.emailValidErrorTip') }),
    },
    {
      component: 'VbenInputPassword',
      componentProps: {
        placeholder: $t('authentication.password'),
      },
      defaultValue: 'Admin@123',
      fieldName: 'password',
      label: $t('authentication.password'),
      rules: z.string().min(1, { message: $t('authentication.passwordTip') }),
    },
  ];
});

const [Form, formApi] = useVbenForm(
  reactive({
    commonConfig: {
      hideLabel: true,
      hideRequiredMark: true,
    },
    schema: formSchema,
    showDefaultActions: false,
  }),
);

function handleCaptchaSuccess() {
  captchaVerified.value = true;
  lockMessage.value = '';
}

async function refreshCaptcha() {
  captchaVerified.value = false;
  sliderRef.value?.resume();
  captchaCode.value = '';
  await loadCaptcha();
}

async function handleLogin() {
  const { valid } = await formApi.validate();
  if (!valid) return;

  if (!captchaCode.value.trim()) {
    lockMessage.value = '请输入图形验证码';
    return;
  }

  // 校验滑块验证
  if (!captchaVerified.value) {
    lockMessage.value = '请先完成滑块验证';
    return;
  }

  lockMessage.value = '';

  const values = await formApi.getValues();
  const params: Record<string, any> = {
    ...values,
    captchaCode: captchaCode.value.trim(),
    captchaId: captchaId.value,
  };

  try {
    await authStore.authLogin(params);
  } catch (error: any) {
    const responseData = error?.response?.data ?? error?.data ?? {};
    lockMessage.value = responseData?.message ?? '登录失败，请检查账号、密码或验证码';
    await refreshCaptcha();
  }
}
</script>

<template>
  <div @keydown.enter.prevent="handleLogin">
    <div class="mb-7 sm:mx-auto sm:w-full sm:max-w-md">
      <h2
        class="mb-3 text-3xl/9 font-bold tracking-tight text-foreground lg:text-4xl"
      >
        {{ $t('authentication.welcomeBack') }} 👋🏻
      </h2>
      <p class="text-sm text-muted-foreground lg:text-md">
        {{ $t('authentication.loginSubtitle') }}
      </p>
    </div>

    <Form />

    <!-- 图形验证码 -->
    <div class="mb-4 mt-1 flex items-center gap-2">
      <input
        v-model="captchaCode"
        :maxlength="4"
        autocomplete="off"
        class="border-input bg-background ring-offset-background placeholder:text-muted-foreground/50 focus-visible:outline-none flex h-10 min-w-0 flex-1 rounded-md border px-3 py-2 text-sm"
        placeholder="请输入图形验证码"
      />
      <div
        class="flex h-10 w-[120px] shrink-0 cursor-pointer items-center justify-center overflow-hidden rounded-md border border-border bg-[#f0f0f0]"
        title="点击刷新验证码"
        @click="loadCaptcha"
      >
        <div
          v-if="captchaSvg"
          class="h-full w-full [&_svg]:block [&_svg]:h-full [&_svg]:w-full"
          v-html="captchaSvg"
        ></div>
        <span v-else class="text-xs text-muted-foreground">
          {{ captchaLoading ? '加载中...' : '点击重试' }}
        </span>
      </div>
      <button
        class="shrink-0 text-xs whitespace-nowrap text-muted-foreground hover:text-primary"
        type="button"
        @click="loadCaptcha"
      >
        {{ captchaLoading ? '加载中' : '换一张' }}
      </button>
    </div>

    <!-- 滑块拖动验证 -->
    <div class="mb-4 mt-1">
      <SliderCaptcha
        ref="sliderRef"
        success-text="验证通过"
        text="请按住滑块，拖动到最右边"
        @success="handleCaptchaSuccess"
      />
    </div>

    <!-- 登录失败提示 -->
    <div v-if="lockMessage" class="mb-4 text-center text-sm text-red-500">
      {{ lockMessage }}
    </div>

    <VbenButton
      :class="{ 'cursor-wait': authStore.loginLoading }"
      :loading="authStore.loginLoading"
      class="w-full"
      @click="handleLogin"
    >
      {{ $t('common.login') }}
    </VbenButton>
  </div>
</template>
